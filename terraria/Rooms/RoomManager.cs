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
    private readonly IPlayer[] _players;

    public readonly MeshGenerator _meshGenerator;
    private readonly WorldCollisionHandler _collisionHandler;

    public IReadOnlyList<CollisionSurface> WorldMesh => _meshGenerator.WorldMesh;


 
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

    internal int CurrentStage => _currRoom + 1;
    internal int BackgroundId => _roomBackgrounds[_currRoom];
    internal int Revision { get; private set; }
    internal void LoadStage(int stage)
    {
        _currRoom = stage - 1;
        LoadCurrentRoom();
    }

    internal int StageCount => _roomFiles.Length;

    internal bool IsRushComplete =>
        _currRoom == _roomFiles.Length - 1 &&
        _bossManager.Bosses.Count > 0 &&
        _bossManager.CurrentHealth == 0;

    public RoomManager(RoomFactory roomFactory, BossManager bossManager, IPlayer player, WorldHandler worldhandler)
        : this(roomFactory, bossManager, player, null, worldhandler)
    {
    }

    internal RoomManager(RoomFactory roomFactory, BossManager bossManager, IPlayer player, IPlayer secondPlayer, WorldHandler worldHandler)
    {
        _roomFactory = roomFactory;
        _blocks = new List<IBlock>();
        _specialBlocks = _blocks.OfType<SpecialBlock>().ToList<SpecialBlock>();
        _bossManager = bossManager;
        _player = player;
        _worldHandler = worldHandler;
        _players = secondPlayer is null ? [player] : [player, secondPlayer];
        _currRoom = 0;
        _meshGenerator = new MeshGenerator(player, _specialBlocks);
        _collisionHandler = new WorldCollisionHandler(_specialBlocks);
    }

    public event Action RoomLoaded;

    public void LoadCurrentRoom()
    {
        Revision++;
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

        for (int i = 0; i < _players.Length; i++)
            RespawnPlayer(i);
    }

    internal void RespawnPlayer(int index)
    {
        _players[index].Position = new Vector2(200 + index * 120, 450);
        _players[index].Velocity = Vector2.Zero;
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
    public void ProcessWorldCollisions(IEntity entity) =>
        _collisionHandler.ProcessWorldCollisions(entity, WorldMesh);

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
            _collisionHandler.DEBUGVoid(spriteBatch, _worldHandler.GetTransformMatrix());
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
        if (input.IsPressed(KeyAction.TriggerDebug) && input.IsNewPress(KeyAction.NextRoom))
        {
            NextRoom();
        }
        if (input.IsPressed(KeyAction.TriggerDebug) && input.IsNewPress(KeyAction.PreviousRoom))
        {
            PreviosRoom();
        }
#endif
        
        UpdateBlocks(gameTime);

        foreach (IPlayer player in _players)
        {
            ProcessWorldCollisions(player);
        }

        bool bossAlive = false;
        foreach(IBoss b in _bossManager.Bosses)
        {
            if(b.Health.CurrentHealth > 0)
            {
                bossAlive = true;
            }
            ProcessWorldCollisions(b);
        }

        if (!bossAlive)
        {
            NextRoom();
        }


        foreach (IPlayer player in _players)
        {
            _collisionHandler.SpecialBlockCollision(player);
        }
    }
}
