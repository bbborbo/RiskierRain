using EntityStates;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using RoR2;
using RoR2.Items;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using static MoreStats.StatHooks;

namespace MoreStats
{
    public static class JumpAPI
    {
        public class JumpSynergyInfo
        {
            public bool isConditionalJump = false;
            public bool didJumpIgnoreRequirements = false;
            public bool isAirJump = false;

            public JumpSynergyInfo(bool isConditionalJump, bool didJumpIgnoreRequirements)
            {
                this.isConditionalJump = isConditionalJump;
                this.didJumpIgnoreRequirements = didJumpIgnoreRequirements;
            }
        }
        public static bool IsDoubleJump(CharacterMotor motor)
        {
            CharacterBody body = motor.body;
            int maxJumpCount = body.maxJumpCount;
            int baseJumpCount = body.baseJumpCount;
            int timesJumped = motor.jumpCount;

            if (timesJumped >= baseJumpCount)
                return true;
            return false;
        }
        public static bool IsBaseJump(CharacterMotor motor, bool mustBeGrounded = false)
        {
            CharacterBody body = motor.body;
            int maxJumpCount = body.maxJumpCount;
            int baseJumpCount = body.baseJumpCount;
            int timesJumped = motor.jumpCount;

            if (mustBeGrounded)
                return timesJumped == 0;

            if (timesJumped < baseJumpCount)
                return true;
            return false;
        }
        public static bool IsLastJump(CharacterMotor motor)
        {
            CharacterBody body = motor.body;
            int maxJumpCount = body.maxJumpCount;
            int baseJumpCount = body.baseJumpCount;
            int timesJumped = motor.jumpCount;

            if (timesJumped >= maxJumpCount - 1)
                return true;
            return false;
        }

        /// <summary>
        /// Only to be used inside of Jump API events. Uses the highest proposed value. 
        /// Calling this method outside of Jump API events will do nothing
        /// </summary>
        public static void ProposeJumpPowerBonusForCurrentJump(float vBonus = 0, float hBonus = 0)
        {
            if (verticalBonus <= vBonus)
                verticalBonus = vBonus;

            if (horizontalBonus <= hBonus)
                horizontalBonus = hBonus;
        }


        static bool initialized = false;
        internal static void Init()
        {
            if (initialized)
                return;
            initialized = true;

            IL.EntityStates.GenericCharacterMain.ProcessJump_bool += InsertConditionalJumpProc;
            IL.EntityStates.GenericCharacterMain.TryPerformJump += InsertJumpBonus;

            OnConditionalJumpLast += EarthboundConditionalJump;
            On.RoR2.Items.RechargeableJumpItemBehaviour.OnJumpServer += RechargeableJumpItemBehaviour_OnJumpServer;
            GetMoreStatCoefficients += EarthboundJumpCt;
        }

        private static void EarthboundJumpCt(CharacterBody sender, MoreStatHookEventArgs args)
        {
            args.jumpCountAdd -= sender.GetBuffCount(DLC4Content.Buffs.RechargeableExtraJump);
        }

        private static void RechargeableJumpItemBehaviour_OnJumpServer(On.RoR2.Items.RechargeableJumpItemBehaviour.orig_OnJumpServer orig, RechargeableJumpItemBehaviour self)
        {
            //FUUUUCCCKKKKK AAHHHHHHHHHH
        }

        private static bool EarthboundConditionalJump(CharacterMotor sender, bool jumpIgnoredRequirements)
        {
            CharacterBody body = sender.body;
            int buffCount = body.GetBuffCount(DLC4Content.Buffs.RechargeableExtraJumpCounter);
            if(buffCount > 0 && body.TryGetComponent(out RechargeableJumpItemBehaviour self))
            {
                self.ResetRechargeTimer();
                self._rechargableJumpsMade++;
                body.RemoveBuffAuthority(DLC4Content.Buffs.RechargeableExtraJumpCounter.buffIndex);
                return true;
            }
            return false;
        }

        #region events
        public delegate bool ConditionalJumpHandler(CharacterMotor sender, bool jumpIgnoredRequirements);
        /// <summary>
        /// Conditional jumps applied to this tier will ALL be triggered simulaneously provided their individual conditions are met to trigger. 
        /// Urgent effects are triggered before other jumps are consumed.
        /// </summary>
        public static event ConditionalJumpHandler OnConditionalJumpUrgent;
        /// <summary>
        /// Conditional jumps applied to this tier will be triggered one at a time based on listener order, before Hopoo Feathers are consumed.
        /// </summary>
        public static event ConditionalJumpHandler OnConditionalJumpPriority;
        /// <summary>
        /// Conditional jumps applied to this tier will be triggered one at a time based on listener order, after Hopoo Feathers are consumed.
        /// </summary>
        public static event ConditionalJumpHandler OnConditionalJumpLast;

        public delegate void OnJumpSynergyHandler(CharacterMotor sender, JumpSynergyInfo jumpSynergyInfo);
        public static event OnJumpSynergyHandler OnJumpEvent;
        #endregion


        private static void InsertConditionalJump(On.EntityStates.GenericCharacterMain.orig_ProcessJump_bool orig, EntityStates.GenericCharacterMain self, bool ignoreRequirements)
        {

            orig(self, ignoreRequirements);

            bool InvokeJumpSequentially(ConditionalJumpHandler jumpEvent)
            {
                foreach (Delegate del in jumpEvent.GetInvocationList())
                {
                    if ((bool)del.DynamicInvoke(self, self.characterBody, verticalBonus))
                        return true;
                }
                return false;
            }
        }
        private static float verticalBonus = 0;
        private static float horizontalBonus = 0;
        private static bool didConditionalJump = false;
        private static bool jumpInputReceived = false;
        private static bool ignoredRequirements = false;

        private static void InsertJumpBonus(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            bool b = c.TryGotoNext(MoveType.Before,
                x => x.MatchCallOrCallvirt<GenericCharacterMain>(nameof(GenericCharacterMain.ApplyJumpVelocity)))
                && c.TryGotoPrev(MoveType.Before,
                x => x.MatchLdarg(out _),
                x => x.MatchLdarg(out _)
                );
            if (!b)
            {
                MoreStatsPlugin.DebugBreakpoint(nameof(InsertJumpBonus), 0);
                return;
            }
            c.Index++;
            c.EmitDelegate<Func<float, float>>((hBonusIn) => AddJumpBonus(hBonusIn, horizontalBonus));
            c.Index++;
            c.EmitDelegate<Func<float, float>>((vBonusIn) => AddJumpBonus(vBonusIn, verticalBonus));

            c.GotoNext(MoveType.After,
                x => x.MatchCallOrCallvirt<GenericCharacterMain>(nameof(GenericCharacterMain.ApplyJumpVelocity))
                );
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Action<GenericCharacterMain>>((self) =>
            {
                OnJumpEvent?.Invoke(self.characterMotor,
                    new JumpSynergyInfo(
                        isConditionalJump: didConditionalJump,
                        didJumpIgnoreRequirements: ignoredRequirements
                        )
                    );
            });

            float AddJumpBonus(float bonusIn, float bonusBonus)
            {
                return bonusIn + bonusBonus;
            }


            bool b2 = c.TryGotoNext(MoveType.After,
                x => x.MatchLdfld<CharacterMotor>(nameof(CharacterMotor.jumpCount)),
                x => x.MatchLdcI4(1)
                );
            if (!b2)
            {
                MoreStatsPlugin.DebugBreakpoint(nameof(InsertJumpBonus), 1);
                return;
            }
            c.EmitDelegate<Func<int, int>>((jumpCountToAdd) =>
            {
                if (didConditionalJump)
                {
                    return 0;
                }
                return jumpCountToAdd; //which would be 1 but idk dont wanna mess with it
            });
        }

        private static void InsertConditionalJumpProc(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            c.Emit(OpCodes.Ldarg_0);
            c.Emit(OpCodes.Ldarg_1);
            c.EmitDelegate<Action<GenericCharacterMain, bool>>((self, ignoreRequirements) =>
            {
                verticalBonus = 0;
                horizontalBonus = 0;
                didConditionalJump = false;
                jumpInputReceived = self.jumpInputReceived;
                ignoredRequirements = ignoreRequirements;
                if (jumpInputReceived == false || self.hasCharacterMotor == false || (self.characterMotor.jumpCount <= 0) || self.isAuthority == false)
                    return;

                if (GetConditionalJump(self, ignoreRequirements))
                {
                    didConditionalJump = true;
                    //self.characterMotor.jumpCount--;
                }
            });

            PatchJumpOnConditionalTrigger(c);

            c.Index = 0;
            PatchConditionalJumpVFX(c);
        }

        private static void PatchConditionalJumpVFX(ILCursor c)
        {
            ILLabel label = c.DefineLabel();
            int rechargeableLoc = 2;
            int rechargeableTogetherLoc = 7;
            bool b1 = c.TryGotoNext(MoveType.Before, x => x.MatchLdsfld(typeof(CharacterBody.CommonAssets).FullName, nameof(CharacterBody.CommonAssets.rechargableJumpEffect)));
            if (b1 == false)
            {
                MoreStatsPlugin.DebugBreakpoint(nameof(PatchConditionalJumpVFX), 1);
                return;
            }
            c.MarkLabel(label);

            bool b2 = c.TryGotoPrev(MoveType.After,
                x => x.MatchLdloc(out _),
                x => x.MatchAdd(),
                x => x.MatchStloc(out rechargeableTogetherLoc)
                );
            if (b2 == false)
            {
                MoreStatsPlugin.DebugBreakpoint(nameof(PatchConditionalJumpVFX), 2);
                return;
            }
            c.EmitDelegate<Func<bool>>(() =>
            {
                return didConditionalJump;
            });
            c.Emit(OpCodes.Brtrue, label);
        }

        private static void PatchJumpOnConditionalTrigger(ILCursor c)
        {
            bool b1 = c.TryGotoNext(MoveType.After,
                x => x.MatchLdfld<GenericCharacterMain>(nameof(GenericCharacterMain.jumpInputReceived)))
                && c.TryGotoNext(MoveType.After,
                x => x.MatchLdloc(out _)
                );
            if (!b1)
            {
                MoreStatsPlugin.DebugBreakpoint(nameof(PatchJumpOnConditionalTrigger), 1);
                return;
            }
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<bool, GenericCharacterMain, bool>>((canJump, characterMain) =>
            {
                if (jumpInputReceived && (canJump || didConditionalJump))
                {
                    return true;
                }
                return false;
            });
        }

        private static bool GetConditionalJump(GenericCharacterMain self, bool jumpIgnoredRequirements)
        {
            bool InvokeJumpSequentially(ConditionalJumpHandler jumpEvent, bool onlyOneJump = true)
            {
                if (jumpEvent == null)
                    return false;

                Delegate[] delegates = jumpEvent.GetInvocationList();
                if (delegates == null || delegates.Length == 0)
                    return false;

                bool hasTriggeredConditionalJump = false;
                foreach (ConditionalJumpHandler del in delegates)
                {
                    if (del.Invoke(self.characterMotor, jumpIgnoredRequirements))
                    {
                        hasTriggeredConditionalJump = true;

                        if (onlyOneJump)
                            break;
                    }
                }
                return hasTriggeredConditionalJump;
            }

            //urgent jumps after grounded jump, before base air jumps
            if (InvokeJumpSequentially(OnConditionalJumpUrgent, onlyOneJump: false))
                return true;

            //base air jumps; if the survivor has no additional base jumps, skip to priority
            if (self.characterMotor.jumpCount < self.characterBody.baseJumpCount)
                return false;

            //priority jumps between base air jumps and air jumps added by items like hopoo
            if (InvokeJumpSequentially(OnConditionalJumpPriority, onlyOneJump: true))
                return true;

            //hopoos; if the character has no jumps from items, skip to last
            if (self.characterMotor.jumpCount < self.characterBody.maxJumpCount)
                return false;

            //last jumps after all other jumps
            if (InvokeJumpSequentially(OnConditionalJumpLast, onlyOneJump: true))
                return true;

            return false;
        }
    }
}
