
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
        HashSet<Vector2> mergedVertically = new HashSet<Vector2>();

        //Horizontal pass       
        

        foreach (Vector2 pos in occupiedPositions)
        {
            bool hasBlockOnTop = occupiedPositions.Contains(new Vector2(pos.X, pos.Y - BlockSize));
            bool hasBlockBelow = occupiedPositions.Contains(new Vector2(pos.X, pos.Y + BlockSize));
            if (mergedHorizontally.Contains(pos) || (hasBlockOnTop && hasBlockBelow))
            {
                continue;
            }

            Vector2 startPos = pos;
            while (occupiedPositions.Contains(new Vector2(startPos.X - BlockSize, startPos.Y)) &&
                !mergedHorizontally.Contains(new Vector2(startPos.X - BlockSize, startPos.Y)) &&
                (!occupiedPositions.Contains(new Vector2(startPos.X - BlockSize, startPos.Y - BlockSize)) ||
                    !occupiedPositions.Contains(new Vector2(startPos.X - BlockSize, startPos.Y + BlockSize))))
            {
                startPos.X -= BlockSize;
            }

            int runLength = 1;
            while (true)
            {
                Vector2 nextPos = new Vector2(startPos.X + (runLength * BlockSize), startPos.Y);
                bool nextExists = occupiedPositions.Contains(nextPos) && !mergedHorizontally.Contains(nextPos);
                bool nextExposed = !occupiedPositions.Contains(new Vector2(nextPos.X, nextPos.Y - BlockSize)) ||
                                !occupiedPositions.Contains(new Vector2(nextPos.X, nextPos.Y + BlockSize));

                if (nextExists && nextExposed)
                {
                    runLength++;
                }
                else
                {
                    break;
                }
            }

            for (int k = 0; k < runLength; k++)
            {
                mergedHorizontally.Add(new Vector2(startPos.X + (k * BlockSize), startPos.Y));
            }

            WorldMesh.Add(new CollisionSurface(new Vector2((int)startPos.X, (int)startPos.Y), runLength * BlockSize, false));
        }

        // vertical pass
        foreach (Vector2 pos in occupiedPositions)
        {
            bool hasExposedSide = !occupiedPositions.Contains(new Vector2(pos.X - BlockSize, pos.Y)) ||
                                !occupiedPositions.Contains(new Vector2(pos.X + BlockSize, pos.Y));
            if (mergedHorizontally.Contains(pos) || mergedVertically.Contains(pos) || !hasExposedSide)
            {
                continue;
            }

            Vector2 startPos = pos;
            while (true)
            {
                Vector2 abovePos = new Vector2(startPos.X, startPos.Y - BlockSize);
                bool aboveHasExposedSide = !occupiedPositions.Contains(new Vector2(abovePos.X - BlockSize, abovePos.Y)) ||
                                        !occupiedPositions.Contains(new Vector2(abovePos.X + BlockSize, abovePos.Y));

                if (occupiedPositions.Contains(abovePos) &&
                    !mergedHorizontally.Contains(abovePos) &&
                    !mergedVertically.Contains(abovePos) &&
                    aboveHasExposedSide)
                {
                    startPos = abovePos;
                }
                else
                {
                    break;
                }
            }

            int runHeight = 1;
            while (true)
            {
                Vector2 nextPos = new Vector2(startPos.X, startPos.Y + (runHeight * BlockSize));
                bool nextHasExposedSide = !occupiedPositions.Contains(new Vector2(nextPos.X - BlockSize, nextPos.Y)) ||
                                        !occupiedPositions.Contains(new Vector2(nextPos.X + BlockSize, nextPos.Y));

                if (occupiedPositions.Contains(nextPos) &&
                    !mergedHorizontally.Contains(nextPos) &&
                    !mergedVertically.Contains(nextPos) &&
                    nextHasExposedSide)
                {
                    runHeight++;
                }
                else
                {
                    break;
                }
            }

            for (int k = 0; k < runHeight; k++)
            {
                mergedVertically.Add(new Vector2(startPos.X, startPos.Y + (k * BlockSize)));
            }

            WorldMesh.Add(new CollisionSurface(new Vector2((int)startPos.X, (int)startPos.Y), runHeight * BlockSize, true));
        }

    }
    
}
