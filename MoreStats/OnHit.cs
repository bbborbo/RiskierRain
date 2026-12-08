using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using RoR2;
using RoR2.Projectile;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using static MoreStats.StatHooks;

namespace MoreStats
{
    public static class OnHit
    {
        static bool initialized = false;
        internal static void Init()
        {
            if (initialized)
                return;
            initialized = true;

            On.RoR2.GlobalEventManager.ProcessHitEnemy += GlobalEventManager_OnHitEnemy;
            IL.RoR2.HealthComponent.TakeDamageProcess += HealthComponent_TakeDamageProcess;
        }

        public delegate void DamageHookEventHandler(HealthComponent victimHealthComponent, CharacterBody attackerBody, DamageInfo damageInfo, bool sureProc, ref float localDamage);
        /// <summary>
        /// Use this event to modify incoming damage. Changes made to the final damage argument will not pass to the proc chain
        /// </summary>
        public static event DamageHookEventHandler GetDamageBehavior; 
        private static FieldReference ThatFuckingField;
        private static TypeDefinition ThatFuckingStructThatIHate;
        private static void HealthComponent_TakeDamageProcess(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            int evilStructLoc = 0;
            bool b1 = c.TryGotoNext(MoveType.After,
                x => x.MatchLdloca(out evilStructLoc),
                x => x.MatchLdarg(0),
                x => x.MatchStfld(out ThatFuckingField)
                );
            if(b1 == false)
            {
                MoreStatsPlugin.DebugBreakpoint(nameof(HealthComponent_TakeDamageProcess), 1);
            }
            c.Index = 0;
            ThatFuckingStructThatIHate = ThatFuckingField.DeclaringType.Resolve();

            bool b2 = c.TryGotoNext(MoveType.After,
                x => x.MatchLdcI4((int)ProcType.SureProc),
                x => x.MatchCallOrCallvirt<ProcChainMask>(nameof(ProcChainMask.HasProc)),
                x => x.MatchStfld(out _)
                );
            if(b2 == false)
            {
                MoreStatsPlugin.DebugBreakpoint(nameof(HealthComponent_TakeDamageProcess), 2);
                return;
            }
            int localDamageLoc = 0;
            bool b3 = c.TryGotoNext(MoveType.After,
                x => x.MatchLdfld<DamageInfo>(nameof(DamageInfo.damage)),
                x => x.MatchStloc(out localDamageLoc)
                );
            if (b3 == false)
            {
                MoreStatsPlugin.DebugBreakpoint(nameof(HealthComponent_TakeDamageProcess), 3);
                return;
            }
            c.Emit(OpCodes.Ldarg_0);
            c.Emit(OpCodes.Ldloc_0);
            c.Emit(OpCodes.Ldfld, ThatFuckingStructThatIHate.Fields[1]);
            c.Emit(OpCodes.Ldloc_0);
            c.Emit(OpCodes.Ldfld, ThatFuckingStructThatIHate.Fields[2]);
            c.Emit(OpCodes.Ldloc_0);
            c.Emit(OpCodes.Ldfld, ThatFuckingStructThatIHate.Fields[3]);
            c.Emit(OpCodes.Ldloc, localDamageLoc);
            c.EmitDelegate<Func<HealthComponent, CharacterBody, DamageInfo, bool, float, float>>((victimHealthComponent, attackerBody, damageInfo, sureProc, localDamage) =>
            {
                GetDamageBehavior?.Invoke(victimHealthComponent, attackerBody, damageInfo, sureProc, ref localDamage);
                return localDamage;
            });
            c.Emit(OpCodes.Stloc, localDamageLoc);
        }

        internal static bool LocalCheckRoll(float percentChance, CharacterMaster master, bool sureProc)
        {
            return sureProc || Util.CheckRoll(percentChance, master);
        }

        public delegate void HitHookEventHandler(CharacterBody attackerBody, DamageInfo damageInfo, CharacterBody victimBody);
        public static event HitHookEventHandler GetHitBehavior;
        private static void GlobalEventManager_OnHitEnemy(On.RoR2.GlobalEventManager.orig_ProcessHitEnemy orig, GlobalEventManager self, DamageInfo damageInfo, GameObject victim)
        {
            if (damageInfo.attacker && damageInfo.procCoefficient > 0f)
            {
                CharacterBody attackerBody = null;
                CharacterBody victimBody = null;
                if (damageInfo.attacker.TryGetComponent(out attackerBody) && victim.TryGetComponent(out victimBody))
                {
                    CharacterMaster attackerMaster = attackerBody.master;
                    if (attackerMaster != null)
                    {
                        //ignite
                        DoIgniteOnHit(damageInfo, victim, attackerBody, victimBody);

                        //other on-hit events
                        GetHitBehavior?.Invoke(attackerBody, damageInfo, victimBody);
                    }
                }
            }
            orig(self, damageInfo, victim);
        }

        private static void DoIgniteOnHit(DamageInfo damageInfo, GameObject victim, CharacterBody attackerBody, CharacterBody victimBody)
        {
            Inventory inv = attackerBody.inventory;
            if (damageInfo.damageType.damageType.HasFlag(DamageType.IgniteOnHit))
                return;

            float burnProcChance = GetMoreStatsFromBody(attackerBody).burnChance;
            if (burnProcChance > 0)
            {
                damageInfo.damageType.damageType |= DamageType.IgniteOnHit;
            }
            //uint? maxStacksFromAttacker = null;
            //if ((damageInfo != null) ? damageInfo.inflictor : null)
            //{
            //    ProjectileDamage component = damageInfo.inflictor.GetComponent<ProjectileDamage>();
            //    if (component && component.useDotMaxStacksFromAttacker)
            //    {
            //        maxStacksFromAttacker = new uint?(component.dotMaxStacksFromAttacker);
            //    }
            //}
            //
            //float burnProcChance = GetMoreStatsFromBody(attackerBody).burnChance;
            //if (burnProcChance > 0)
            //{
            //    //Debug.Log("Burn proc chance: " + burnProcChance);
            //    if (Util.CheckRoll(burnProcChance, attackerBody.master))
            //    {
            //        InflictDotInfo inflictDotInfo = new InflictDotInfo
            //        {
            //            attackerObject = damageInfo.attacker,
            //            victimObject = victim,
            //            totalDamage = new float?(damageInfo.damage * 0.5f),
            //            damageMultiplier = 1f,
            //            dotIndex = DotController.DotIndex.Burn,
            //            maxStacksFromAttacker = maxStacksFromAttacker
            //        };
            //        StrengthenBurnUtils.CheckDotForUpgrade(inv, ref inflictDotInfo);
            //        DotController.InflictDot(ref inflictDotInfo);
            //    }
            //}
        }
    }
}
