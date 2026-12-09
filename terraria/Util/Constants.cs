using Microsoft.Xna.Framework;

namespace terraria
{
    public static class Constants
    {
        //compile time constants 
        //Game vars
        public const string AppName = "Shameless Terraria ripoff";
        public const int WindowWidth = 1280;
        public const int WindowHeight = 720;
        //block vars
        public const uint BlockSize = 24;

        //==================================================
        //Changable values 

        //World movement vars
        public static float FollowSpeed = 0.78f;//between (0.70f - 0.85f)
        public static float MaxCameraDistance = 600f;
        public static float VoidHeight = 1000f; //void layer where anything below gets teleported to the sky
        //Movement vars
        public static float Gravity = 0.98f;//acceleration
        //difficulty
        public static uint Difficulty = 0;// 0 is Easy, 1 is Medium 2 is Hard

        public static void ResetSecretSettings()
        {
            FollowSpeed = 0.78f;
            Gravity = 0.98f;
            VoidHeight = 1000f;
        }

        //player enums
        public enum PlayerMovementEffects
        {
            None,
            Slowed,
            Burning,
            Frozen
        }
    }
}    

