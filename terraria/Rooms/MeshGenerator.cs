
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

    
}
