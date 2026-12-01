#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Xna.Framework.Content;
using MonoGameLibrary.Graphics;

namespace terraria.Hitboxes;

internal sealed class SpriteCatalog
{
    internal sealed record Entry(string Id, string Asset, string Name, bool Animated = false);

    private readonly ContentManager _content;
    private readonly Dictionary<string, TextureAtlas> _atlases = new();

    public SpriteCatalog(ContentManager content)
    {
        _content = content;
    }

    public IEnumerable<Entry> List()
    {
        string root = Path.GetFullPath(_content.RootDirectory, AppContext.BaseDirectory);
        string bossDirectory = Path.Combine(root, "Bosses");
        if (!Directory.Exists(bossDirectory))
        {
            yield break;
        }

        foreach (string path in Directory.EnumerateFiles(bossDirectory, "*.xml"))
        {
            XElement atlas;
            try
            {
                atlas = XDocument.Load(path).Root;
            }
            catch (XmlException)
            {
                continue;
            }

            if (atlas?.Name != "TextureAtlas")
            {
                continue;
            }

            string asset = RelativeAsset(root, path);
            foreach (string name in Names(atlas, "Animations", "Animation"))
            {
                yield return new Entry($"{asset}#{name}", asset, name, Animated: true);
            }

            foreach (string name in Names(atlas, "Regions", "Region"))
            {
                yield return new Entry($"{asset}#{name}", asset, name);
            }
        }
    }

    public IReadOnlyList<TextureRegion> Load(Entry entry)
    {
        if (!_atlases.TryGetValue(entry.Asset, out TextureAtlas atlas))
        {
            atlas = TextureAtlas.FromFile(_content, entry.Asset);
            _atlases.Add(entry.Asset, atlas);
        }

        return entry.Animated ? atlas.GetAnimation(entry.Name).Frames : [atlas.GetRegion(entry.Name)];
    }

    private static IEnumerable<string> Names(XElement atlas, string group, string child) =>
        atlas.Element(group)?.Elements(child)
            .Select(element => (string)element.Attribute("name"))
            .Where(name => !string.IsNullOrEmpty(name)) ?? Enumerable.Empty<string>();

    private static string RelativeAsset(string root, string path) =>
        Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
}
#endif
