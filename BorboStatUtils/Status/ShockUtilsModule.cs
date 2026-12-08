using RoR2.Skills;
using System;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using R2API;
using RoR2;
using EntityStates;
using UnityEngine.Networking;
using UnityEngine;
using R2API.Networking.Interfaces;
using R2API.Networking;

namespace RainrotSharedUtils.Status
{
    public static class ShockUtilsModule
    {
        /// <summary>
        /// Victim, LastHitAttacker, DamageTaken. Called on Shock state exit when the victim's health threshold is below the exit fraction. 
        /// </summary>
        public static Action<CharacterBody, CharacterBody, float> OnShockBreak;
        public static float shockForceExitFraction = 0.10f;
        public static float shockForceExitFractionUpgraded = 0.10f;
        private static bool _showShockMarker = false;
        public static bool showShockMarker
        {
            get
            {
                if (Assets.shockMarker != null)
                    return _showShockMarker;
                return Assets.shockMarker.isHidden == false;
            }
            set
            {
                if(Assets.shockMarker != null)
                {
                    Assets.shockMarker.isHidden = !value;
                }
                _showShockMarker = value;
            }
        }

        public delegate bool UpgradeShockHandler(SetStateOnHurt victim, CharacterBody victimBody, CharacterBody attackerBody);
        /// <summary>
        /// Conditional jumps applied to this tier will ALL be triggered simulaneously provided their individual conditions are met to trigger. 
        /// Urgent effects are triggered before other jumps are consumed.
        /// </summary>
        public static event UpgradeShockHandler GetShockUpgrade;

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
            NetworkingAPI.RegisterMessageType<SyncSetUpgradedShock>();
        }
        internal static void ApplyShockMarker(SetStateOnHurt self, CharacterBody body, float duration = 5)
        {
            if (NetworkServer.active && self.canBeStunned && self.targetStateMachine.CanInterruptState(InterruptPriority.Pain))
            {
                body.AddTimedBuff(Assets.shockMarker, duration);
            }
        }

        public static void SetShockWithUpgrade(SetStateOnHurt self, CharacterBody victimBody, CharacterBody attackerBody, float duration = 5)
        {
            ApplyShockMarker(self, victimBody, duration);
            if (ShockUtilsModule.InvokeGetShockUpgrade(self, victimBody, attackerBody) == false)
            {
                self.SetShock(duration);
                return;
            }
            SetUpgradedShock(self, duration);
            //SetStateOnHurt.CustomStateInfo info = default(SetStateOnHurt.CustomStateInfo);
            //info.duration = duration;
            //info.genericBool = true;
            //self.SetCustomState(EntityStateCatalog.GetStateIndex(typeof(ShockStateRedFixed)), InterruptPriority.Pain, info);
        }

        internal static bool InvokeGetShockUpgrade(SetStateOnHurt sender, CharacterBody victimBody, CharacterBody attackerBody)
        {
            if (UseShockChanges == false)
                return false;
            if (GetShockUpgrade == null)
                return false;

            return GetShockUpgrade.Invoke(sender, victimBody, attackerBody);
        }
        #region upgraded shock garbage
        private static void SetUpgradedShock(SetStateOnHurt self, float duration)
        {
            if (!NetworkServer.active)
            {
                Debug.LogWarning("[Server] function 'System.Void RoR2.SetStateOnHurt::SetUpgradedShock(System.Single)' called on client");
                return;
            }
            if (!self.canBeStunned)
            {
                return;
            }
            if (self.hasEffectiveAuthority)
            {
                SetUpgradedShockInternal(self,duration);
                return;
            }
            CallRpcSetUpgradedShock(self,duration);
        }
        private static void CallRpcSetUpgradedShock(SetStateOnHurt self, float duration)
        {
            if (!NetworkServer.active)
            {
                Debug.LogError("RPC Function RpcSetShock called on client.");
                return;
            }
            new SyncSetUpgradedShock(self.gameObject, duration).Send(R2API.Networking.NetworkDestination.Clients);
        }
        internal static void RpcSetUpgradedShock(SetStateOnHurt self, float duration)
        {
            if (self.hasEffectiveAuthority)
            {
                SetUpgradedShockInternal(self, duration);
            }
        }
        private static void SetUpgradedShockInternal(SetStateOnHurt self, float duration)
        {
            float modifiedDuration = self.GetModifiedDuration(duration, typeof(ShockState));
            if (self.targetStateMachine)
            {
                ShockStateRed shockState = new ShockStateRed();
                shockState.shockDuration = modifiedDuration;
                self.targetStateMachine.SetInterruptState(shockState, InterruptPriority.Pain);
            }
            EntityStateMachine[] array = self.idleStateMachine;
            for (int i = 0; i < array.Length; i++)
            {
                array[i].SetNextStateToMain();
            }
        }
        #endregion
    }
}
