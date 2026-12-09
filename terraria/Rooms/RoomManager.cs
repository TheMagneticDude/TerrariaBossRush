using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using terraria.World;
using terraria.Blocks;
using terraria.Bosses;
using terraria.Players;
using terraria.Collision;
using terraria.Entity;
using static terraria.Constants;
using Microsoft.Xna.Framework.Graphics;
using System.Linq;



namespace terraria.Rooms;

public class RoomManager
{
    private readonly RoomFactory _roomFactory;
    private readonly List<IBlock> _blocks;
    private List<SpecialBlock> _specialBlocks;
    private readonly BossManager _bossManager;
    private readonly WorldHandler _worldHandler;
    private readonly IPlayer _player;

    public readonly MeshGenerator _meshGenerator;
    private readonly WorldCollisionHandler _collisionHandler;


 
    private readonly string[] _roomFiles =
    {
        "slime_room.csv",
        "cthulhu_room.csv",
        "bee_room.csv"
    };

    private readonly int[] _roomBackgrounds =
    {
        0,
        1,
        2
    };

    private int _currRoom;

    public RoomManager(RoomFactory roomFactory, BossManager bossManager, IPlayer player, WorldHandler worldHandler)
    {
        _roomFactory = roomFactory;
        _blocks = new List<IBlock>();
        _specialBlocks = _blocks.OfType<SpecialBlock>().ToList<SpecialBlock>();
        _bossManager = bossManager;
        _player = player;
        _worldHandler = worldHandler;
        _currRoom = 0;
        _meshGenerator = new MeshGenerator(player, _specialBlocks);
        _collisionHandler = new WorldCollisionHandler(player, _specialBlocks);
    }

    public event Action RoomLoaded;

    public void LoadCurrentRoom()
    {
        RoomLoaded?.Invoke();
        _worldHandler.SetBackground(_roomBackgrounds[_currRoom]);
        _blocks.Clear();
        _specialBlocks.Clear();
        _bossManager.Clear();

        string roomFile = Path.Combine(
            AppContext.BaseDirectory,
            "Content",
            "Rooms",
            _roomFiles[_currRoom]
        );

        List<RoomObjectData> roomData = _roomFactory.LoadRoom(roomFile);

        for (int i = 0; i < roomData.Count; i++)
        {
            object gameObject = _roomFactory.CreateObject(roomData[i]);

            if (gameObject is IBlock block)
            {
                _blocks.Add(block);
            }
            else if (gameObject is IBoss boss)
            {
                _bossManager.Add(boss);
            }
        }

        _meshGenerator.LoadMesh(_blocks);//load collision mesh


        _specialBlocks.Clear();
        _specialBlocks.AddRange(_blocks.OfType<SpecialBlock>());

        _player.Position = new Vector2(200, 450);
        _player.Velocity = Vector2.Zero;
    }

    public void ResetRoom()
    {
        _currRoom = 0;
        LoadCurrentRoom();
    }

    public void NextRoom()
    {
        if (_currRoom < _roomFiles.Length - 1)
        {
            _currRoom++;
            LoadCurrentRoom();
        }
    }

    public void PreviosRoom()
    {
        if (_currRoom > 0)
        {
            _currRoom--;
            LoadCurrentRoom();
        }
    }
    

    public void DrawBlocks(SpriteBatch spriteBatch)
    {
        for (int i = 0; i < _blocks.Count; i++)
        {
            _blocks[i].Draw(spriteBatch);
        }
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        DrawBlocks(spriteBatch);

        if (DEBUG.ShowHitboxes)
        {
            _collisionHandler.DEBUGHitbox(spriteBatch, _meshGenerator.WorldMesh);
        }
    }

    public void UpdateBlocks(GameTime gameTime)
    {
        for (int i = 0; i < _blocks.Count; i++)
        {
        _blocks[i].Update(gameTime);
        }
    }

    public void Update(PlayerInput input, GameTime gameTime)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (input.IsNewPress(KeyAction.Reset))
        {
            ResetRoom();
        }
#if DEBUG
        else if (DEBUG.ShowHitboxes && input.IsNewPress(KeyAction.NextRoom))
        {
            NextRoom();
        }
        else if (DEBUG.ShowHitboxes && input.IsNewPress(KeyAction.PreviousRoom))
        {
            PreviosRoom();
        }
#endif
        
        UpdateBlocks(gameTime);

        _collisionHandler.ProcessWorldCollisions(_player, _meshGenerator.WorldMesh);
        bool bossAlive = false;
        foreach(IBoss b in _bossManager.Bosses)
        {
            if(b.Health.CurrentHealth > 0)
            {
                bossAlive = true;
            }
            _collisionHandler.ProcessWorldCollisions(b, _meshGenerator.WorldMesh);
        }

        if (!bossAlive)
        {
            NextRoom();
        }


        _collisionHandler.SpecialBlockCollision();
    }
}
