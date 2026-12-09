using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

using terraria.Blocks;
using terraria.Bosses;
using terraria.Entity;
using terraria.Players;
using static terraria.Constants;

namespace terraria.Collision;

public sealed class WorldCollisionHandler
{
    private readonly List<SpecialBlock> _specialBlocks;

    public WorldCollisionHandler(List<SpecialBlock> specialBlocks)
    {
        _specialBlocks = specialBlocks;
    }

    public void ProcessWorldCollisions(IEntity e, IReadOnlyList<CollisionSurface> worldMesh)
    {
        ArgumentNullException.ThrowIfNull(e);
        ArgumentNullException.ThrowIfNull(worldMesh);


        float movementMultiplier = e is IBoss boss ? boss.Health.Effects.MovementMultiplier : 1f;

        
        if(e.Position.Y >= VoidHeight){e.Position = new Vector2(e.Position.X, -VoidHeight);} //teleport entity back up

        if (e is EyeOfCthulhu || e is QueenBee)
        {
            e.Position += e.Velocity * movementMultiplier;
            e.Hitbox.Update(e.Position);
            return;
        }//eye and bee should be incorporeal and unaffected by collision
    

        if (e is IBoss)
        {
            ProcessBossCollisions(e, worldMesh, movementMultiplier);
            return;
        }
        
        
        e.Hitbox.Update(e.Position);
        Rectangle startBounds = e.Hitbox.BoundingBox;

        //process projected x collision first
        Vector2 projectedX = new Vector2(e.Position.X + (e.Velocity.X * movementMultiplier), e.Position.Y);
        e.Position = projectedX;
        e.Hitbox.Update(e.Position);

        for (int i = 0; i < worldMesh.Count; i++)
        {
            CollisionSurface surface = worldMesh[i];
            Rectangle surfaceRect = surface.BoundingBox;
            if (startBounds.Bottom <= surfaceRect.Top + 1 || startBounds.Top >= surfaceRect.Bottom - 1) continue;//ignore floors/cealings horizontal collision

            if (e.Hitbox.BoundingBox.Intersects(surfaceRect))
            {
                ResolveXAxisCollision(e,surface, surfaceRect);
                e.Hitbox.Update(e.Position);
            }
        }

        

        Rectangle postXBounds = e.Hitbox.BoundingBox;
        e.IsGrounded = false;

        // process projected y collision second
        Vector2 projectedY = new Vector2(e.Position.X, e.Position.Y + (e.Velocity.Y * movementMultiplier));
        e.Position = projectedY;
        e.Hitbox.Update(e.Position);

        for (int i = 0; i < worldMesh.Count; i++)
        {
            CollisionSurface surface = worldMesh[i];
            Rectangle surfaceRect = surface.BoundingBox;
            if (postXBounds.Right <= surfaceRect.Left || postXBounds.Left >= surfaceRect.Right) continue;//ignore walls vertical collision
            

            if (e.Hitbox.BoundingBox.Intersects(surfaceRect))
            {
                ResolveYAxisCollision(e,surface, surfaceRect);
                e.Hitbox.Update(e.Position);
            }
        }
        
        if (e is IPlayer player)
        {
            UpdatePlayerGroundContact(player, worldMesh);
        }
    }


    private void ProcessBossCollisions(IEntity e, IReadOnlyList<CollisionSurface> worldMesh, float movementMultiplier)
    {
        //stop quantum tunneling slimes
        Vector2 totalDisplacement = e.Velocity * movementMultiplier;
        float maxAxisMove = Math.Max(Math.Abs(totalDisplacement.X), Math.Abs(totalDisplacement.Y));
        float maxStepSize = BlockSize * 0.5f;
        int steps = Math.Max(1, (int)Math.Ceiling(maxAxisMove / maxStepSize));

        e.IsGrounded = false;

        for (int step = 0; step < steps; step++)
        {
            Vector2 stepDisplacement = e.Velocity * movementMultiplier / steps;

            e.Hitbox.Update(e.Position);
            Rectangle startBounds = e.Hitbox.BoundingBox;

            // 1. Projected X collision
            e.Position = new Vector2(e.Position.X + stepDisplacement.X, e.Position.Y);
            e.Hitbox.Update(e.Position);

            for (int i = 0; i < worldMesh.Count; i++)
            {
                CollisionSurface surface = worldMesh[i];
                Rectangle surfaceRect = surface.BoundingBox;
                if (startBounds.Bottom <= surfaceRect.Top || startBounds.Top >= surfaceRect.Bottom)
                    continue;

                if (e.Hitbox.BoundingBox.Intersects(surfaceRect))
                {
                    ResolveXAxisCollision(e, surface, surfaceRect);
                    e.Hitbox.Update(e.Position);
                }
            }

            Rectangle postXBounds = e.Hitbox.BoundingBox;

            // project Y collision
            e.Position = new Vector2(e.Position.X, e.Position.Y + stepDisplacement.Y);
            e.Hitbox.Update(e.Position);

            for (int i = 0; i < worldMesh.Count; i++)
            {
                CollisionSurface surface = worldMesh[i];
                Rectangle surfaceRect = surface.BoundingBox;
                if (postXBounds.Right <= surfaceRect.Left || postXBounds.Left >= surfaceRect.Right)
                    continue;

                if (e.Hitbox.BoundingBox.Intersects(surfaceRect))
                {
                    ResolveYAxisCollision(e, surface, surfaceRect);
                    e.Hitbox.Update(e.Position);
                }
            }
        }

        e.Hitbox.Update(e.Position);
        for (int i = 0; i < worldMesh.Count; i++)
        {
            Rectangle surfaceRect = worldMesh[i].BoundingBox;
            Rectangle bounds = e.Hitbox.BoundingBox;
            if (!bounds.Intersects(surfaceRect))
                continue;

            int overlapX = Math.Min(bounds.Right, surfaceRect.Right) - Math.Max(bounds.Left, surfaceRect.Left);
            int overlapY = Math.Min(bounds.Bottom, surfaceRect.Bottom) - Math.Max(bounds.Top, surfaceRect.Top);

            if (overlapY <= overlapX)
            {
                ResolveYAxisCollision(e, worldMesh[i], surfaceRect);
            }
            else
            {
                ResolveXAxisCollision(e, worldMesh[i], surfaceRect);
            }
            e.Hitbox.Update(e.Position);
        }
    }


    
    private static void UpdatePlayerGroundContact(IPlayer player, IReadOnlyList<CollisionSurface> worldMesh)
    {
        ArgumentNullException.ThrowIfNull(worldMesh);
        // Rectangle bounds truncate subpixel movement. Keep floor contact when
        // gravity moves the feet less than one pixel, but never during a jump.
        if (player.Velocity.Y < 0 || player.IsGrounded) return;

        float feet = player.Position.Y + player.Hitbox.BoundingBox.Height;
        Rectangle bounds = player.Hitbox.BoundingBox;
        foreach (CollisionSurface surface in worldMesh)
        {
            if (surface.VerticalOrientation) continue;
            Rectangle floor = surface.BoundingBox;
            float gap = floor.Top - feet;
            if (bounds.Right > floor.Left && bounds.Left < floor.Right &&
                gap >= -1f && gap <= 1f)
            {
                player.Position = new Vector2(player.Position.X,
                    floor.Top - bounds.Height);
                player.Velocity = new Vector2(player.Velocity.X, 0f);
                player.IsGrounded = true;
                player.Hitbox.Update(player.Position);
                return;
            }
        }
    }

    public void ResolveXAxisCollision(IEntity e, CollisionSurface surface, Rectangle surfaceRect)
    {
        ArgumentNullException.ThrowIfNull(e);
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
            else
            {//fallback collision if overlapping with 0 x velocity
                int overlapLeft = bounds.Right - surfaceRect.Left;
                int overlapRight = surfaceRect.Right - bounds.Left;
                newLocation.X = overlapLeft < overlapRight ? surfaceRect.Left - bounds.Width: surfaceRect.Right;
            }
        // Check if the entity is a boss
        }else if (e is IBoss boss)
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
            else if (e is Slime && bounds.Intersects(surfaceRect))
            {
                int pushLeft = bounds.Right - surfaceRect.Left;
                int pushRight = surfaceRect.Right - bounds.Left;
                newLocation.X = pushLeft <= pushRight
                    ? surfaceRect.Left - halfWidth
                    : surfaceRect.Right + halfWidth;
            }
        }

        
        

        e.Position = newLocation;
        e.Velocity = new Vector2(0, e.Velocity.Y);
    }

    public void ResolveYAxisCollision(IEntity e, CollisionSurface surface, Rectangle surfaceRect)
    {
        ArgumentNullException.ThrowIfNull(e);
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
            else if (e is Slime && bounds.Intersects(surfaceRect))
            {
                int pushUp = bounds.Bottom - surfaceRect.Top;
                int pushDown = surfaceRect.Bottom - bounds.Top;
                bool resolveUp = pushUp <= pushDown;
                if (resolveUp)
                    e.IsGrounded = true;
                newLocation.Y = resolveUp
                    ? surfaceRect.Top - halfHeight
                    : surfaceRect.Bottom + halfHeight;
            }
        }

        

        e.Position = newLocation;
        e.Velocity = new Vector2(e.Velocity.X, 0);
    }
    public void SpecialBlockCollision(IPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);
        // Use the resolved position, including a one-pixel probe below the feet.
        player.SpecialHitbox.Update(player.Position);
        PlayerMovementEffects effect = PlayerMovementEffects.None;
        foreach(SpecialBlock sb in _specialBlocks)
        {
            if (player.SpecialHitbox.Intersects(sb.Hitbox))
            {
                if (effect != PlayerMovementEffects.Burning)
                {
                    effect = sb.MovementEffect;
                }
            }
        }
        player.SetBlockContactEffect(effect);
    }

    public void DEBUGHitbox(SpriteBatch sb, IReadOnlyList<CollisionSurface> worldMesh)
    {
        ArgumentNullException.ThrowIfNull(worldMesh);
        foreach(CollisionSurface s in worldMesh)
        {
            s.DrawDebug(sb);
        }
    }

    public void DEBUGVoid(SpriteBatch sb, Matrix cameraTransform)
    {//line showing void
        Matrix inverseTransform = Matrix.Invert(cameraTransform);

        float screenLeftWorldX = Vector2.Transform(Vector2.Zero, inverseTransform).X;
        float screenRightWorldX = Vector2.Transform(new Vector2(sb.GraphicsDevice.Viewport.Width, 0f), inverseTransform).X;

        sb.Draw(
            texture: DEBUG.BlankTexture,
            position: new Vector2(screenLeftWorldX, VoidHeight),
            sourceRectangle: null,
            color: Color.Red,
            rotation: 0f,
            origin: Vector2.Zero,
            scale: new Vector2(screenRightWorldX - screenLeftWorldX, 1f),
            effects: SpriteEffects.None,
            layerDepth: 0f
        );
    }



}
