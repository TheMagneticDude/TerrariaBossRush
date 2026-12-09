
using Microsoft.Xna.Framework;
using System.Collections.Generic;
using static terraria.Constants;
using static terraria.Constants;
using System;
using Microsoft.Xna.Framework.Graphics;

namespace terraria.World;

//interface layer to convert between pixel space (absolute position on screen) and world space (actual coordinates in game)
public class WorldHandler
{
    public static WorldHandler Instance { get; private set; }
    public Vector2 ScreenCenter { get; private set; }
    public Vector2 CameraPosition { get; set; }
    public Vector2 CameraVelocity { get; set; }
    public int BackgroundID {get;set;}
    public List<Texture2D> BackgroundTextures {get;}


    public WorldHandler(int screenWidth, int screenHeight, List<Texture2D> bt)
    {
        ScreenCenter = new Vector2(screenWidth / 2f, screenHeight / 2f);
        CameraPosition = Vector2.Zero;
        CameraVelocity = Vector2.Zero;
        BackgroundTextures = bt;
        BackgroundID = 0;

        Instance = this;
    }

    public void Update(Vector2 targetPos)
    {
        const float stiffness = 0.035f;

        // (0.70f - 0.85f)
        float damping = FollowSpeed;

        Vector2 displacement = targetPos - CameraPosition;

        // Pull camera velocity toward the target, then bleed off momentum via damping
        CameraVelocity = (CameraVelocity + displacement * stiffness) * damping;
        CameraPosition += CameraVelocity;
    }
    public static Vector2 WorldToPixelSpace(Vector2 worldPosition)
    {
        return worldPosition - Instance.CameraPosition + Instance.ScreenCenter;
    }

    public static Vector2 PixelToWorldSpace(Vector2 screenPosition)
    {
        return screenPosition + Instance.CameraPosition - Instance.ScreenCenter;
    }


    //apparently this works on every sprite in the game
    public Matrix GetTransformMatrix()
    {
        return Matrix.CreateTranslation(new Vector3(-CameraPosition.X, -CameraPosition.Y, 0)) *
               Matrix.CreateTranslation(new Vector3(ScreenCenter.X, ScreenCenter.Y, 0));
    }

    public void SetBackground(int id)
    {
        BackgroundID = id;
    }

   
}