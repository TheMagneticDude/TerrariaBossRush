using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using terraria.Players;
using PlayerInventory = terraria.Inventory.Inventory;

namespace terraria.Hotbar;

public class PlayerHotbar
{
    private readonly PlayerInventory _inventory;
    private IHotbarEntry _lastSelectedEntry;

    public PlayerInventory Inventory => _inventory;

    public int Count => Math.Min(10, _inventory.Count);

    public int SelectedSlot { get; private set; }

    public IHotbarEntry SelectedEntry
    {
        get { return _inventory.GetEntry(SelectedSlot); }
    }

    public PlayerHotbar(PlayerInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);

        _inventory = inventory;
        SelectedSlot = 0;
    }

    public IHotbarEntry GetEntry(int slot)
    {
        if (slot < 0 || slot >= Count)
        {
            throw new ArgumentOutOfRangeException(nameof(slot));
        }

        return _inventory.GetEntry(slot);
    }

    public void UseSelected(IPlayer player)
    {
        RefreshSelectedEntry(player);
        SelectedEntry.Use(player);
    }

    public void SelectSlot(int slot, IPlayer player)
    {
        if (slot < 0)
        {
            slot = Count - 1;
        }
        else if (slot >= Count)
        {
            slot = 0;
        }

        SelectedSlot = slot;
        RefreshSelectedEntry(player);
    }

    private void RefreshSelectedEntry(IPlayer player)
    {
        IHotbarEntry entry = SelectedEntry;

        if (!ReferenceEquals(entry, _lastSelectedEntry))
        {
            entry.Select(player);
            _lastSelectedEntry = entry;
        }
    }

    public void Update(GameTime gameTime, IPlayer player)
    {
        RefreshSelectedEntry(player);

        for (int i = 0; i < _inventory.Count; i++)
        {
            IHotbarEntry entry = _inventory.GetEntry(i);
            entry.Update(gameTime, player);
        }
    }

    public void Draw(SpriteBatch spriteBatch, IPlayer player)
    {
        for (int i = 0; i < _inventory.Count; i++)
        {
            IHotbarEntry entry = _inventory.GetEntry(i);
            entry.Draw(spriteBatch, player);
        }
    }
}
