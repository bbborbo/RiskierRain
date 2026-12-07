using RoR2.Skills;
using System;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using R2API;
using RoR2;

namespace RainrotSharedUtils.Status
{
    public static class ShockUtilsModule
    {
        /// <summary>
        /// Victim, LastHitAttacker, DamageTaken. Called on Shock state exit when the victim's health threshold is below the exit fraction. 
        /// </summary>
        public static Action<CharacterBody, CharacterBody, float> OnShockBreak;
        public static float shockForceExitFraction = 0.10f;
        static bool _UseShockChanges = false;
        public static bool UseShockChanges
        {
            get
            {
                return _UseShockChanges;
            }
            set
            {
                if(value == true)
                {
                }
                _UseShockChanges = true;
            }
        }

        public static void Init()
        {

        }
    }
}
