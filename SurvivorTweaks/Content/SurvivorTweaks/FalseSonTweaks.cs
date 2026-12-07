using EntityStates;
using EntityStates.FalseSon;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using R2API;
using RainrotSharedUtils;
using RoR2;
using RoR2.Projectile;
using RoR2.Skills;
using SurvivorTweaks.Modules;
using SurvivorTweaks.States.FalseSon;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;
using static RainrotSharedUtils.Styling;

namespace SurvivorTweaks.SurvivorTweaks
{
    public class FalseSonTweaks : SurvivorTweakBase<FalseSonTweaks>
    {
        [AutoConfig("Growth (Passive) : Use Percent Health Bonuses", 
            "Set to true to rework False Sons growth calculation to consider % max health gains. " +
            "This config may be replaced in the future by a vote from mods with soft compatibility. " +
            "Vanilla is false.", true)]
        public static bool UsePercentHealthBonuses = false;
        [AutoConfig(": Base Damage Stat", "Scales 20% per level. Vanilla is 12.0", 14.0f)]
        public static float baseDamage = 14f; //1f
        [AutoConfig(": Base Health Regeneration Stat", "Scales 20% per level. Vanilla is 1.0", 2.0f)]
        public static float baseRegen = 2f; //1f

        [AutoConfig("Growth (Passive) : Base Growth Value",
            "Determines the base max stock of Lunar Spikes and Lunar Stakes. " +
            "Vanilla is 4.", 6)]
        public static int baseGrowth = 6;//4
        [AutoConfig("Growth (Passive) : Growth Cost Initial Percent",
            "The starting requirement for additional Growth.", 0.08f)]
        public static float growthPercentCostBase = 0.08f;
        [AutoConfig("Growth (Passive) : Growth Cost Per Growth Percent",
            "The amount of scaling requirement for additional Growth.", 0.02f)]
        public static float growthPercentCostStack = 0.02f;
        [AutoConfig("Growth (Passive) : Tampering Attack Speed",
            "Expressed as a percentage (eg 0.05 is 5%). Vanilla is 0.05", 0.05f)]
        public static float tamperAttackSpeed = 0.05f;//0.05f
        [AutoConfig("Growth (Passive) : Tampering Movement Speed",
            "Expressed as a percentage (eg 0.04 is 4%). Vanilla is 0.05", 0.04f)]
        public static float tamperMoveSpeed = 0.04f;//0.05f
        [AutoConfig("Growth (Passive) : Tampering Armor",
            "Vanilla is 2.5", 0.0f)]
        public static float tamperArmor = 0f;//2.5f
        [AutoConfig("Growth (Passive) : Tampering Health Regeneration",
            "Does not scale with level. Vanilla is 2.5", 0.0f)]
        public static float tamperRegen = 0.0f;//2.5f
        [AutoConfig("Step of the Brothers (Utility) : Use Regenerative Keyword",
            "If true, False Son will heal for 5% of his max health for every enemy hit by Step of the Brothers. " +
            "Vanilla is false.", true)]
        public static bool dashRegen = true;
        [AutoConfig("Lunar Spikes (Secondary) : Use Duplex Keyword",
            "If true, Lunar Spikes will be reworked into a two-blast shotgun attack consuming all available stock. " +
            "Vanilla is false.", true)]
        public static bool spikeDuplex = true;
        [AutoConfig("Lunar Spikes (Secondary) : Duplex Damage Coefficient",
            "Expressed as a percentage (eg 1.0 is 100%). Does not affect Lunar Spikes if this rework is disabled. Vanilla is 2.0", 2.0f)]
        public static float spikeDuplexDamageCoefficient = 2f;//2f
        [AutoConfig("Lunar Spikes (Secondary) : Duplex Proc Coefficient",
            "Does not affect Lunar Spikes if this rework is disabled. Vanilla is 1.0", 0.67f)]
        public static float spikeDuplexProcCoefficient = 0.67f;//1.0f
        public override string survivorName => "False Son (Survivor)";

        public override string bodyName => "FalseSon";

        public override void Init()
        {
            base.Init();
            SurvivorTweaksPlugin.LoadAsync<GameObject>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC2_FalseSon.FalseSonBody_prefab, (result) =>
            {
                bodyObject = result;
                GetSkillsFromBodyObject(bodyObject);

                CharacterBody body = bodyObject.GetComponent<CharacterBody>();
                body.baseRegen = baseRegen;
                body.levelRegen = baseRegen * 0.2f;
                body.baseDamage = baseDamage;
                body.levelDamage = baseDamage * 0.2f;

                if (result.TryGetComponent(out FalseSonController passiveController))
                {
                    passiveController.baseLunarSpikeValue = baseGrowth;
                }
            });
            ChangePassive();
            ChangeVanillaPrimary();
            ChangeVanillaSecondaries();
            ChangeVanillaUtilities();
            ChangeVanillaSpecials();
        }

        private void ChangePassive()
        {
            On.RoR2.FalseSonController.GetBonusHealth += ConvertGrowthHealthToFraction;
            On.RoR2.FalseSonController.Start += AdjustGrowthFormula;
            //On.RoR2.CharacterBody.ComputeTamperedHeartBonus += AdjustTamperStatBonuses;

            FalseSonController.tamperedHeartMoveSpeed = tamperMoveSpeed;
            FalseSonController.tamperedHeartAttackSpeed = tamperAttackSpeed;
            FalseSonController.tamperedHeartArmor = tamperArmor;
            FalseSonController.tamperedHeartHealthRegen = tamperRegen;

            LanguageAPI.Add("FALSESON_PASSIVE_DESCRIPTION",
                $"Unused Lunar Spikes give <style=cIsUtility>+{tamperAttackSpeed.AsPercent()} attack speed</style>" +
                (tamperArmor > 0 ? $" and <style=cIsUtility>+{tamperArmor} armor</style>. " : ". ") +
                $"Used spikes give <style=cIsUtility>+{tamperMoveSpeed.AsPercent()} movement speed</style>" +
                (tamperRegen > 0 ? $"and <style=cIshealing>+2.5 health regeneration</style>." : ". ")
                );
        }

        private float AdjustTamperStatBonuses(On.RoR2.CharacterBody.orig_ComputeTamperedHeartBonus orig, CharacterBody self, FalseSonController.TamperingHeartBonusType bonusType)
        {
            if (bonusType == FalseSonController.TamperingHeartBonusType.HealthRegen || bonusType == FalseSonController.TamperingHeartBonusType.Armor)
                return 0;
            return orig(self, bonusType);
        }

        private void AdjustGrowthFormula(On.RoR2.FalseSonController.orig_Start orig, FalseSonController self)
        {
            if (UsePercentHealthBonuses)
            {
                self.baseLunarSpikeValue = baseGrowth;
                self.ceilingCapModifier += baseGrowth - 4;
                self.growthStartCost = growthPercentCostBase;
                self.defaultGrowthLevelCostIncrease = growthPercentCostStack;
            }
            orig(self);
        }

        private float ConvertGrowthHealthToFraction(On.RoR2.FalseSonController.orig_GetBonusHealth orig, FalseSonController self)
        {
            float growth = orig(self);
            if (UsePercentHealthBonuses == false || growth <= 0)
                return growth;
            return growth / self.characterBody.maxBonusHealth;
        }

        private void ChangeVanillaPrimary()
        {
            On.EntityStates.FalseSon.ClubSwing.GetMinimumInterruptPriority += ClubSwing_GetMinimumInterruptPriority;
            SharedUtilsPlugin.LoadAsync<SkillDef>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC2_FalseSon.FalseSonBodyClub_asset, (club) =>
            {
                club.interruptPriority = InterruptPriority.Skill;
            });
        }

        private InterruptPriority ClubSwing_GetMinimumInterruptPriority(On.EntityStates.FalseSon.ClubSwing.orig_GetMinimumInterruptPriority orig, ClubSwing self)
        {
            return InterruptPriority.PrioritySkill;
        }

        private void ChangeVanillaSecondaries()
        {
            Content.AddEntityState(typeof(LunarSpikesDuplex));

            if(spikeDuplex == true)
            {
                SharedUtilsPlugin.LoadAsync<SkillDef>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC2_FalseSon.FalseSonBodyLunarSpikes_asset, (shotgun) =>
                {
                    shotgun.keywordTokens = new string[] { "KEYWORD_LUNARRUIN", "KEYWORD_AGILE", "KEYWORD_GROWTH", SharedUtilsPlugin.dualTriggerKeywordToken };
                    shotgun.requiredStock = 1;
                    shotgun.stockToConsume = 0;
                    SerializableEntityStateType lunarSpikesDuplex = new SerializableEntityStateType(typeof(LunarSpikesDuplex));
                    shotgun.activationState = lunarSpikesDuplex;
                    if(UsePercentHealthBonuses)
                        shotgun.baseMaxStock = baseGrowth;
                });

                LanguageAPI.Add("FALSESON_SECONDARY_DESCRIPTION",
                    $"<style=cIsUtility>Duplex Trigger</style>. <style=cIsUtility>Agile</style>. " +
                    $"Throw a blast of Lunar Spikes for <style=cIsDamage>{spikeDuplexDamageCoefficient.AsPercent()} damage</style>" +
                    $", each inflicting <style=cIsUtility>Lunar Ruin</style>. " +
                    $"Gain more Lunar Spikes through <style=cIsHealing>Growth</style>.");
            }
            SharedUtilsPlugin.LoadAsync<SkillDef>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC2_FalseSon.FalseSonLunarStake_asset, (stake) =>
            {
                if (UsePercentHealthBonuses)
                    stake.baseMaxStock = baseGrowth / 2;
            });
        }

        private void LunarSpikes_OnEnter(On.EntityStates.FalseSon.LunarSpikes.orig_OnEnter orig, LunarSpikes self)
        {
            Debug.Log(self.primaryForcedExitAnimationName);
            orig(self);
        }

        private void ChangeVanillaUtilities()
        {
            IL.EntityStates.FalseSon.StepBrothers.FixedUpdate += StepBrothers_FixedUpdate;

            SharedUtilsPlugin.LoadAsync<SkillDef>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC2_FalseSon.FalseSonBodyStep_asset, (stepBrothers) =>
            {
                stepBrothers.keywordTokens = new string[] { "KEYWORD_RAPID_REGEN" };
            });

            LanguageAPI.Add("FALSESON_UTILITY_DESCRIPTION",
                $"{HealingColor("Regenerative")}. Dash a short distance, " +
                $"generating an explosion of <style=cIsDamage>200% damage</style> " +
                $"for every enemy hit. <style=cIsUtility>Two uses</style>.");
        }

        private void StepBrothers_FixedUpdate(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            bool b1 = c.TryGotoNext(MoveType.After,
                x => x.MatchCallOrCallvirt<OverlapAttack>(nameof(OverlapAttack.Fire))
                );
            if(b1 == false)
            {
                SharedUtilsPlugin.DebugBreakpoint(nameof(StepBrothers_FixedUpdate));
                return;
            }
            c.Emit(OpCodes.Dup);
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Action<bool, StepBrothers>>((didHit, self) =>
            {
                if (didHit && dashRegen)
                {
                    self.characterBody.AddTimedBuffAuthority(RoR2Content.Buffs.CrocoRegen.buffIndex, 0.5f);
                }
            });
        }

        private void ChangeVanillaSpecials()
        {
            SharedUtilsPlugin.LoadAsync<SkillDef>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC2_FalseSon.FalseSonBodyLaser_asset, (laser) =>
            {
                laser.interruptPriority = InterruptPriority.Skill;
            });
            On.EntityStates.FalseSon.LaserFather.GetMinimumInterruptPriority += LaserFather_GetMinimumInterruptPriority;
            On.EntityStates.FalseSon.LaserFatherCharged.GetMinimumInterruptPriority += LaserFatherCharged_GetMinimumInterruptPriority;
        }

        private InterruptPriority LaserFatherCharged_GetMinimumInterruptPriority(On.EntityStates.FalseSon.LaserFatherCharged.orig_GetMinimumInterruptPriority orig, LaserFatherCharged self)
        {
            return InterruptPriority.PrioritySkill;
        }

        private InterruptPriority LaserFather_GetMinimumInterruptPriority(On.EntityStates.FalseSon.LaserFather.orig_GetMinimumInterruptPriority orig, LaserFather self)
        {
            return InterruptPriority.PrioritySkill;
        }
    }
}
