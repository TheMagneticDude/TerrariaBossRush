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
        public static float FollowSpeed = 0.05f;//between 0f and 1f
        public static float VoidHeight = 800f; //void layer where anything below gets teleported to the sky
        //Movement vars
        public static float Gravity = 0.98f;//acceleration
        //difficulty
        public static uint Difficulty = 0;// 0 is Easy, 1 is Medium 2 is Hard

        public static void ResetSecretSettings()
        {
            FollowSpeed = 0.05f;
            Gravity = 0.98f;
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

