
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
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
    private readonly IPlayer _player;

    public readonly MeshGenerator _meshGenerator;


 
    private readonly string[] _roomFiles =
    {
        "SlimeRoom.csv",
        "CthulhuRoom.csv",
        "BeeRoom.csv"
    };

    private int _currRoom;

    public RoomManager(RoomFactory roomFactory, BossManager bossManager, IPlayer player)
    {
        _roomFactory = roomFactory;
        _blocks = new List<IBlock>();
        _specialBlocks = _blocks.OfType<SpecialBlock>().ToList<SpecialBlock>();
        _bossManager = bossManager;
        _player = player;
        _currRoom = 0;
        _meshGenerator = new MeshGenerator(player, _specialBlocks);
    }

    public event Action RoomLoaded;

    public void LoadCurrentRoom()
    {
        RoomLoaded?.Invoke();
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

        _specialBlocks = _blocks.OfType<SpecialBlock>().ToList<SpecialBlock>();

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
    public void ProcessWorldCollisions(IEntity e)
    {
        ArgumentNullException.ThrowIfNull(e);
        float movementMultiplier = e is IBoss boss ? boss.Health.Effects.MovementMultiplier : 1f;
        //process x collision first
        Vector2 loc = new Vector2(e.Position.X, e.Position.Y);
        loc.X += e.Velocity.X * movementMultiplier; // project one tick into the future
        e.Position = loc;
        e.Hitbox.Update(e.Position);

        for (int i = 0; i < _meshGenerator.WorldMesh.Count; i++)
        {
            CollisionSurface surface = _meshGenerator.WorldMesh[i];
            if (!surface.VerticalOrientation) continue;

            Rectangle surfaceRect = surface.BoundingBox;
            if (e.Hitbox.BoundingBox.Intersects(surfaceRect))
            {
                _meshGenerator.ResolveXAxisCollision(e,surface, surfaceRect);
                e.Hitbox.Update(e.Position);
            }
        }

        

        e.IsGrounded = false;

        // process y collision second
        loc = new Vector2(e.Position.X, e.Position.Y);
        loc.Y += e.Velocity.Y * movementMultiplier; // project one tick into the future
        e.Position = loc;
        e.Hitbox.Update(e.Position);

        for (int i = 0; i < _meshGenerator.WorldMesh.Count; i++)
        {
            CollisionSurface surface = _meshGenerator.WorldMesh[i];
            if (surface.VerticalOrientation) continue;

            Rectangle surfaceRect = surface.BoundingBox;
            if (e.Hitbox.BoundingBox.Intersects(surfaceRect))
            {
                _meshGenerator.ResolveYAxisCollision(e,surface, surfaceRect);
                e.Hitbox.Update(e.Position);
            }
        }
        _meshGenerator.UpdatePlayerGroundContact();
    }


    private void DEBUGHitbox(SpriteBatch sb)
    {
        foreach(CollisionSurface s in _meshGenerator.WorldMesh)
        {
            s.DrawDebug(sb);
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
            DEBUGHitbox(spriteBatch);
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
        else if (input.IsPressed(KeyAction.TriggerDebug) && input.IsNewPress(KeyAction.NextRoom))
        {
                NextRoom();
        }
        else if (input.IsPressed(KeyAction.TriggerDebug) && input.IsNewPress(KeyAction.PreviousRoom))
        {
            PreviosRoom();
        }
        
        UpdateBlocks(gameTime);

        ProcessWorldCollisions(_player);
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


        _meshGenerator.SpecialBlockCollision();
    }
}
