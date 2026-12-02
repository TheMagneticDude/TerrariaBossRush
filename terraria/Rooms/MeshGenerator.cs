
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

public class MeshGenerator
{
    public List<CollisionSurface> WorldMesh {get; set;} //contains all merged collision surfaces (this is to prevent internal collisions behaving weirdly)
    private readonly IPlayer _player;
    private List<SpecialBlock> _specialBlocks;


    public MeshGenerator(IPlayer player, List<SpecialBlock> specialBlocks)
    {
        _specialBlocks =  specialBlocks;
        _player = player;
        WorldMesh = new List<CollisionSurface>();
        
    }

    public void LoadMesh(List<IBlock> blockList)
    {
        ArgumentNullException.ThrowIfNull(blockList);

        WorldMesh.Clear();//make sure previous room's mesh doesent persist
        
        //very efficient for lookups
        HashSet<Vector2> occupiedPositions = new HashSet<Vector2>();

        foreach(IBlock b in blockList)
        {
            occupiedPositions.Add(b.Position);
        }


        HashSet<Vector2> mergedHorizontally = new HashSet<Vector2>();//tracks blocks already merged horizontally so vertical pass doesent need to scan them
        

        //Horizontal pass       
        for (int i = 0; i < blockList.Count; i++)
        {
            Vector2 startPos = blockList[i].Position;

            bool hasBlockOnTop = occupiedPositions.Contains(new Vector2(startPos.X, startPos.Y - BlockSize));
            if (mergedHorizontally.Contains(startPos) || hasBlockOnTop)
            {
                continue;
            }

            int runLength = 1;

            bool nextExists = true;
            bool nextHasBlockOnTop = false;
            while (nextExists && !nextHasBlockOnTop)
            {
                Vector2 nextPos = new Vector2(startPos.X + (runLength * BlockSize), startPos.Y);
                nextExists = occupiedPositions.Contains(nextPos);
                nextHasBlockOnTop = occupiedPositions.Contains(new Vector2(nextPos.X, nextPos.Y - BlockSize));

                if (nextExists && !nextHasBlockOnTop)
                {
                    runLength++;
                }
            }

            
            bool hasBlockBelow = occupiedPositions.Contains(new Vector2(startPos.X, startPos.Y + BlockSize));
            //means this is likely the top of a column
            if (runLength == 1 && hasBlockBelow)
            {
                continue;
            }

            // all blocks in this strip have been merged
            for (int k = 0; k < runLength; k++)
            {
                mergedHorizontally.Add(new Vector2(startPos.X + (k * BlockSize), startPos.Y));
            }

            WorldMesh.Add(new CollisionSurface(new Vector2((int)startPos.X,(int)startPos.Y), runLength * BlockSize, false));
        }



        //remaining vertical pass
        int j = 0;
        while (j < blockList.Count)
        {
            Vector2 startPos = blockList[j].Position;

            // sip if already scanned by the horizontal pass
            if (mergedHorizontally.Contains(startPos))
            {
                j++;
                continue;
            }

            bool hasExposedSide = !occupiedPositions.Contains(new Vector2(startPos.X - BlockSize, startPos.Y)) || !occupiedPositions.Contains(new Vector2(startPos.X + BlockSize, startPos.Y));//check both sides
            if (!hasExposedSide)
            {
                j++;
                continue;
            }

            int runHeight = 1;
            while (j + runHeight < blockList.Count)
            {
                Vector2 nextPos = blockList[j + runHeight].Position;
                Vector2 expectedPos = new Vector2(startPos.X, startPos.Y + (runHeight * BlockSize));

                bool nextHasExposedSide = !occupiedPositions.Contains(new Vector2(nextPos.X - BlockSize, nextPos.Y)) || !occupiedPositions.Contains(new Vector2(nextPos.X + BlockSize, nextPos.Y));

                if (nextPos == expectedPos && !mergedHorizontally.Contains(nextPos) && nextHasExposedSide)
                {
                    runHeight++;
                }
                else
                {
                    break;
                }
            }


            WorldMesh.Add(new CollisionSurface(new Vector2((int)startPos.X,(int)startPos.Y), runHeight * BlockSize, true));

            j += runHeight;
        }


    }

    public void UpdatePlayerGroundContact()
    {
        // Rectangle bounds truncate subpixel movement. Keep floor contact when
        // gravity moves the feet less than one pixel, but never during a jump.
        if (_player.Velocity.Y < 0 || _player.IsGrounded) return;

        float feet = _player.Position.Y + _player.Hitbox.BoundingBox.Height;
        Rectangle bounds = _player.Hitbox.BoundingBox;
        foreach (CollisionSurface surface in WorldMesh)
        {
            if (surface.VerticalOrientation) continue;
            Rectangle floor = surface.BoundingBox;
            float gap = floor.Top - feet;
            if (bounds.Right > floor.Left && bounds.Left < floor.Right &&
                gap >= -1f && gap <= 1f)
            {
                _player.Position = new Vector2(_player.Position.X,
                    floor.Top - bounds.Height);
                _player.Velocity = new Vector2(_player.Velocity.X, 0f);
                _player.IsGrounded = true;
                _player.Hitbox.Update(_player.Position);
                return;
            }
        }
    }

    public void ResolveXAxisCollision(IEntity e, CollisionSurface surface, Rectangle surfaceRect)
    {
        Rectangle bounds = e.Hitbox.BoundingBox;
        Vector2 newLocation = e.Position;

        if (e is IPlayer player)
        {
            if (e.Velocity.X > 0)
            {
                //moving right, push left
                newLocation.X = surfaceRect.Left - bounds.Width;
            }
            else if (e.Velocity.X < 0)
            {
                //moving left, push right
                newLocation.X = surfaceRect.Right;
            
        }
        // Check if the entity is a boss
        else if (e is IBoss boss)
        {
            float halfWidth = bounds.Width / 2f;

            if (e.Velocity.X > 0)
            {
                //moving right, push left
                newLocation.X = surfaceRect.Left - halfWidth;
            }
            else if (e.Velocity.X < 0)
            {
                //moving left, push right
                newLocation.X = surfaceRect.Right + halfWidth;
            }
        }

        
        }

        e.Position = newLocation;
        e.Velocity = new Vector2(0, e.Velocity.Y);
    }

    public void ResolveYAxisCollision(IEntity e, CollisionSurface surface, Rectangle surfaceRect)
    {
        Rectangle bounds = e.Hitbox.BoundingBox;
        Vector2 newLocation = e.Position;

        if (e is IPlayer player)
        {
            if (e.Velocity.Y > 0)
            {
                //falling, push poiu
                newLocation.Y = surfaceRect.Top - bounds.Height;
                e.IsGrounded = true;
            }
            else if (e.Velocity.Y < 0)
            {
                //moving up, puish down
                newLocation.Y = surfaceRect.Bottom;
            }
            else
            {
                e.IsGrounded = false;
            }
        }
        // Check if the entity is a boss
        else if (e is IBoss boss)
        {
            float halfHeight = bounds.Height / 2f;
            if (e.Velocity.Y > 0)
            {
                //falling, push poiu
                newLocation.Y = surfaceRect.Top - halfHeight;
                e.IsGrounded = true;
            }
            else if (e.Velocity.Y < 0)
            {
                //moving up, puish down
                newLocation.Y = surfaceRect.Bottom + halfHeight;
            }
        }

        

        e.Position = newLocation;
        e.Velocity = new Vector2(e.Velocity.X, 0);
    }
    public void SpecialBlockCollision()
    {
        // Use the resolved position, including a one-pixel probe below the feet.
        _player.SpecialHitbox.Update(_player.Position);
        PlayerMovementEffects effect = PlayerMovementEffects.None;
        foreach(SpecialBlock sb in _specialBlocks)
        {
            if (_player.SpecialHitbox.Intersects(sb.Hitbox))
            {
                if (effect != PlayerMovementEffects.Burning)
                {
                    effect = sb.MovementEffect;
                }
            }
        }
        _player.SetBlockContactEffect(effect);
    }

    public void DEBUGHitbox(SpriteBatch sb)
    {
        foreach(CollisionSurface s in WorldMesh)
        {
            s.DrawDebug(sb);
        }
    }
}
