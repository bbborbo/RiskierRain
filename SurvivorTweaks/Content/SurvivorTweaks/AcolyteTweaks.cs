using BepInEx;
using EntityStates.Treebot.Weapon;
using R2API;
using R2API.Utils;
using RainrotSharedUtils;
using RainrotSharedUtils.Components;
using RoR2;
using RoR2.Projectile;
using RoR2.Skills;
using SurvivorTweaks.Modules;
using System;
using UnityEngine;
using static MoreStats.StatHooks;
using static RainrotSharedUtils.Styling;
using static R2API.RecalculateStatsAPI;
using MonoMod.Cil;
using Mono.Cecil.Cil;
using UnityEngine.Networking;

namespace SurvivorTweaks.SurvivorTweaks
{
    public class AcolyteTweaks : SurvivorTweakBase<AcolyteTweaks>
    {
        public static int acoBaseArmor = 20;
        public static float acoFinisherDuration = 1f;
        public static float acoSacrificeDuration = 0.5f;//1f
        public override string survivorName => "Acolyte";

        public override string bodyName => "AcolyteBody";

        public override void Init()
        {
            base.Init();

            CommonAssets.AddAcoReworkAssets();
            SurvivorTweaksPlugin.LoadAsync<GameObject>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC4_Acolyte.AcolyteBody_prefab, (result) =>
            {
                bodyObject = result;
                GetSkillsFromBodyObject(bodyObject);

                CharacterBody body = bodyObject.GetComponent<CharacterBody>();
                body.baseArmor = acoBaseArmor;
            });

            ChangeSpecial();
        }

        private void ChangeSpecial()
        {
            SharedUtilsPlugin.LoadAsync<SkillDef>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC4_Acolyte.Sacrifice_asset, (sacrifice) =>
            {
                //sacrifice.keywordTokens = new string[] { "KEYWORD_ACOLYTE_RECOVERABLE_HEALTH", "KEYWORD_LITANY" };
                //sacrifice.attackSpeedBuffsRestockSpeed = false;
                sacrifice.interruptPriority = EntityStates.InterruptPriority.PrioritySkill;
            });
            On.EntityStates.Acolyte.Weapon.Sacrifice.SacrificeOrb.OnArrival += SacrificeOrb_OnArrival;
            On.EntityStates.Acolyte.Weapon.Sacrifice.OnEnter += SacrificeOnEnter;
            IL.RoR2.AcolyteFormController.OnKilledOtherServer += SacrificeOnExecute;
            GetMoreStatCoefficients += AcolyteTweaks_GetMoreStatCoefficients;

            //LanguageAPI.Add("ACOLYTE_SPECIAL_DESCRIPTION", "Deal <style=cIsDamage>1000% damage</style>, and gain 2 <style=cIsDamage>Convictions</style>. Kills grant an extra Conviction. At <style=cIsDamage>7</style> Convictions, invoke your <style=cIsHealth>Litany</style>.");
        }

        private void AcolyteTweaks_GetMoreStatCoefficients(CharacterBody sender, MoreStatHookEventArgs args)
        {
            args.ModifyBaseExecutionThreshold(0.15f, sender.HasBuff(CommonAssets.acoExecutionDebuff));
        }

        private void SacrificeOrb_OnArrival(On.EntityStates.Acolyte.Weapon.Sacrifice.SacrificeOrb.orig_OnArrival orig, EntityStates.Acolyte.Weapon.Sacrifice.SacrificeOrb self)
        {
            if(NetworkServer.active && self.target != null && self.target.healthComponent.alive)
            {
                self.target.healthComponent.body.AddTimedBuff(CommonAssets.acoExecutionDebuff, acoFinisherDuration);
            }
            orig(self);
        }

        private void SacrificeOnExecute(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            bool b1 = c.TryGotoNext(MoveType.After,
                x => x.MatchCallOrCallvirt<RoR2.ProcChainMask>(nameof(ProcChainMask.HasProc))
                );
            if(b1 == false)
            {
                SharedUtilsPlugin.DebugBreakpoint(nameof(SacrificeOnExecute));
                return;
            }
            c.Emit(OpCodes.Ldarg_1);
            c.EmitDelegate<Func<bool, DamageReport, bool>>((hasProc, damageReport) =>
            {
                return hasProc || damageReport.victimBody.HasBuff(CommonAssets.acoExecutionDebuff);
            });
        }

        private void SacrificeOnEnter(On.EntityStates.Acolyte.Weapon.Sacrifice.orig_OnEnter orig, EntityStates.Acolyte.Weapon.Sacrifice self)
        {
            self.baseDuration = 0.5f; //1f
            orig(self);
        }
    }
}
