using EntityStates;
using EntityStates.Huntress;
using EntityStates.Huntress.HuntressWeapon;
using EntityStates.Huntress.Weapon;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using R2API;
using RainrotSharedUtils;
using RoR2;
using RoR2.Projectile;
using RoR2.Skills;
using SurvivorTweaks.Modules;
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
    class HuntressTweaks : SurvivorTweakBase<HuntressTweaks>
    {
        public static bool isLoaded;

        [AutoConfig(": Base Damage", "Scales 20% per level. Vanilla is 12", 10f)]
        public static float baseDamage = 10f; //12

        [AutoConfig("Secondary (Laser Glaive) : Damage Coefficient", "Expressed as a percentage (eg 3.4 is 340%). Vanilla is 2.5", 3.4f)]
        public static float glaiveBaseDamage = 3.4f; //2.5f
        [AutoConfig("Secondary (Laser Glaive) : Damage Multiplier Per Bounce", "Exponential. Vanilla is 1.1", 1.1f)]
        public static float glaiveBounceDamage = 1.1f; //1.1f

        [AutoConfig("Secondary (Laser Cyclone) : Damage Coefficient", "Expressed as a percentage (eg 4.0 is 4.0%). Vanilla is 6.0", 4.0f)]
        public static float cycloneDamage = 4.0f;//6.0f
        [AutoConfig("Secondary (Laser Cyclone) : Damage Coefficient Per Combo", "Expressed as a percentage (eg 2.0 is 200%). Vanilla is 6.0", 2.0f)]
        public static float cycloneDamagePerCombo = 2.0f;//6.0f
        [AutoConfig("Secondary (Laser Cyclone) : Base Cooldown", "Expressed in seconds. Vanilla is 3", 4.0f)]
        public static float cycloneBaseCooldown = 4.0f; //3.0f

        [AutoConfig("Special : Armor Boost While Aiming", 
            "If true, Huntress gains a small armor boost (value unbeknownst to me) while aiming either of her Special abilities. Vanilla is false", true)]
        public static bool huntressUltProtection = true;

        [AutoConfig("Special (Arrow Rain) : Base Cooldown", "Expressed in seconds. Vanilla is 12", 22f)]
        public static float arrowRainCooldown = 22; //12
        [AutoConfig("Special (Arrow Rain) : Damage Area Radius", "Expressed in meters. Vanilla is 7.5", 14f)]
        public static float arrowRainRadius = 14; // 7.5f
        [AutoConfig("Special (Arrow Rain) : Tick Proc Coefficient", "Vanilla is 0.7", 0.3f)]
        public static float arrowRainProcCoeff = 0.3f; //0.2f
        [AutoConfig("Special (Arrow Rain) : Damage Coefficient Per Second", "Expressed as a percentage (eg 4.0 is 400%). Vanilla is 3.3", 4f)]
        public static float arrowRainDamageCoeffPerSecond = 4f; //3.3f
        [AutoConfig("Special (Arrow Rain) : Tick Frequency", "Expressed in ticks per second. Vanilla is 3", 4f)]
        public static float arrowRainHitFrequency = 4f; //3f
        [AutoConfig("Special (Arrow Rain) : Damage Area Duration", "Maximum duration of damage area. Expressed in seconds. Vanilla is 6", 8f)]
        public static float arrowRainLifetime = 8f; //6f

        [AutoConfig("Special (Ballista) : Base Cooldown", "Expressed in seconds. Vanilla is 12", 18f)]
        public static float ballistaCooldown = 18; //12
        [AutoConfig("Special (Ballista) : Damage Coefficient", "Expressed as a percentage (eg 7.0 is 700%). Vanilla is 9", 7f)]
        public static float ballistaDamageCoefficient = 7f; //9
        [AutoConfig("Special (Ballista) : Proc Coefficient", "Vanilla is 1", 2f)]
        public static float ballistaProcCoefficient = 2.0f; //1.0f
        [AutoConfig("Special (Ballista) : Slayer Damage Type", "If true, Ballista deals more damage to targets with lower health. Vanilla is false", true)]
        public static bool ballistaSlayer = true;

        public override string survivorName => "Huntress";

        public override string bodyName => "HuntressBody";

        public override void Init()
        {
            base.Init();
            SurvivorTweaksPlugin.LoadAsync<GameObject>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_Base_Huntress.HuntressBody_prefab, (result) =>
            {
                bodyObject = result;
                GetSkillsFromBodyObject(bodyObject);

                CharacterBody body = bodyObject.GetComponent<CharacterBody>();
                body.baseDamage = baseDamage;
                body.levelDamage = body.baseDamage * 0.2f;

            });
            ChangeVanillaPrimary();
            ChangeVanillaSecondaries();
            ChangeVanillaUtilities();
            ChangeVanillaSpecials();
        }

        private void ChangeVanillaPrimary()
        {
        }
        private void ChangeVanillaSecondaries()
        {
            LanguageAPI.Add("HUNTRESS_SECONDARY_DESCRIPTION", $"Throw a seeking glaive that bounces " +
                $"up to <style=cIsDamage>6</style> times " +
                $"for <style=cIsDamage>{Tools.ConvertDecimal(glaiveBaseDamage)} damage</style>. " +
                $"Damage increases by <style=cIsDamage>{Tools.ConvertDecimal(glaiveBounceDamage - 1)}</style> per bounce.");
            On.EntityStates.Huntress.HuntressWeapon.ThrowGlaive.OnEnter += BuffGlaive;
            On.RoR2.Orbs.LightningOrb.PickNextTarget += ChangeGlaiveTargeting;
            On.RoR2.Orbs.LightningOrb.Begin += ChangeGlaiveProperties;


            On.EntityStates.Huntress.HuntressWeapon.ThrowCycloneKickable.OnEnter += ThrowCycloneKickable_OnEnter;
            IL.EntityStates.Huntress.HuntressWeapon.CatchCyclone.FixedUpdate += CatchCyclone_FixedUpdate;
            On.EntityStates.Huntress.HuntressWeapon.CatchCyclone.OnEnter += CatchCycloneDuration;
            On.RoR2.Skills.HuntressCycloneSkillDef.OnCurrentProjectileInstanceDiscovered += HuntressCycloneSkillDef_OnCurrentProjectileInstanceDiscovered;
            On.RoR2.Skills.HuntressCycloneSkillDef.OnCurrentProjectileInstanceLost += HuntressCycloneSkillDef_OnCurrentProjectileInstanceLost; ;
            SharedUtilsPlugin.LoadAsync<SkillDef>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_Base_Huntress.ThrowCyclone_Kick_asset, (laserCyclone) =>
            {
                laserCyclone.keywordTokens = new string[] { SharedUtilsPlugin.monoTriggerKeywordToken };
                laserCyclone.baseMaxStock = 1;
                laserCyclone.bonusStockMultiplier = 1;
                laserCyclone.baseRechargeInterval = cycloneBaseCooldown;
                laserCyclone.beginSkillCooldownOnSkillEnd = true;
                laserCyclone.resetCooldownTimerOnUse = true;
                laserCyclone.isCooldownBlockedUntilManuallyReset = true;
            });
            LanguageAPI.Add("HUNTRESS_SECONDARY_ALT_DESCRIPTION", 
                $"{UtilityColor("Mono-Trigger")}. Throw a spinning glaive for <style=cIsDamage>{cycloneDamage.AsPercent()} damage per second</style>. " +
                $"When catching the glaive, repeat the input to charge the cyclone. " +
                $"Damage increases by <style=cIsDamage>+{cycloneDamagePerCombo.AsPercent()}</style> per charge.");
        }

        private void HuntressCycloneSkillDef_OnCurrentProjectileInstanceLost(On.RoR2.Skills.HuntressCycloneSkillDef.orig_OnCurrentProjectileInstanceLost orig, HuntressCycloneSkillDef self, HuntressCycloneSkillDef.InstanceData instanceData, GameObject projectileInstance)
        {
            instanceData.skillSlot.SetBlockedCooldownSkillState(false);
            orig(self, instanceData, projectileInstance);
        }

        private void HuntressCycloneSkillDef_OnCurrentProjectileInstanceDiscovered(On.RoR2.Skills.HuntressCycloneSkillDef.orig_OnCurrentProjectileInstanceDiscovered orig, HuntressCycloneSkillDef self, HuntressCycloneSkillDef.InstanceData instanceData, GameObject projectileInstance)
        {
            instanceData.skillSlot.SetBlockedCooldownSkillState(true);
            orig(self, instanceData, projectileInstance);
        }

        private static float GetCycloneCatchDurationModifier(CatchCyclone self)
        {
            return self.attackSpeedStat / (1 + ((float)self.comboCounter * 0.30f));
        }

        private void CatchCycloneDuration(On.EntityStates.Huntress.HuntressWeapon.CatchCyclone.orig_OnEnter orig, CatchCyclone self)
        {
            orig(self);
            self.duration *= GetCycloneCatchDurationModifier(self);
        }

        private void CatchCyclone_FixedUpdate(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            int matches = 0;
            while (c.TryGotoNext(MoveType.After,
                x => x.MatchLdloc(out _),
                x => x.MatchCallOrCallvirt<GenericSkill>("get_stock"))
                )
            {
                c.Emit(OpCodes.Pop);
                c.Emit(OpCodes.Ldc_I4, 676767);
                matches++;
            }
            Debug.LogError("Lasyer Cyclone stock matches: [" + matches + "/2]");

            c.Index = 0;

            bool b2 = c.TryGotoNext(MoveType.After,
                x => x.MatchLdsfld<CatchCyclone>(nameof(CatchCyclone.earlyInputDetectionDuration))
                );
            if(b2 == false)
            {
                SharedUtilsPlugin.DebugBreakpoint(nameof(CatchCyclone_FixedUpdate));
                return;
            }
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<float, CatchCyclone, float>>((window, self) =>
            {
                return window * GetCycloneCatchDurationModifier(self);
            });
        }

        private void ThrowCycloneKickable_OnEnter(On.EntityStates.Huntress.HuntressWeapon.ThrowCycloneKickable.orig_OnEnter orig, ThrowCycloneKickable self)
        {
            if(self.isAuthority && self.isKick == false)
            {
                self.comboCounter = (byte)self.skillLocator.secondary.stock;
                self.skillLocator.secondary.RemoveAllStocks();
            }
            orig(self);
        }

        private void ChangeGlaiveProperties(On.RoR2.Orbs.LightningOrb.orig_Begin orig, RoR2.Orbs.LightningOrb self)
        {
            orig(self);
            if (self.lightningType != RoR2.Orbs.LightningOrb.LightningType.HuntressGlaive)
                return;

            self.canBounceOnSameTarget = false;
        }

        private HurtBox ChangeGlaiveTargeting(On.RoR2.Orbs.LightningOrb.orig_PickNextTarget orig, RoR2.Orbs.LightningOrb self, Vector3 position)
        {
            if(self.lightningType != RoR2.Orbs.LightningOrb.LightningType.HuntressGlaive)
                return orig(self, position);

            int lastBounce = self.bouncedObjects.Count;
            int i = lastBounce % 2;
            if(self.bouncedObjects.Count > i)
            {
                HealthComponent hc = self.bouncedObjects[i];
                if (hc != null && hc.alive)
                {
                    HurtBox hb = hc.body.mainHurtBox;
                    if (hb)
                    {
                        return hb;
                    }
                    else
                        Log.Error("glaive orb target has no hurtbox!");
                }
            }

            HurtBox newTarget = orig(self, position);
            if(newTarget != null)
            {
                if (self.bouncedObjects.Count > i)
                    self.bouncedObjects[i] = newTarget.healthComponent;
            }
            return newTarget;
        }

        private void BuffGlaive(On.EntityStates.Huntress.HuntressWeapon.ThrowGlaive.orig_OnEnter orig, ThrowGlaive self)
        {
            ThrowGlaive.damageCoefficient = glaiveBaseDamage;
            ThrowGlaive.damageCoefficientPerBounce = glaiveBounceDamage;
            orig(self);
        }

        private void ChangeVanillaUtilities()
        { 
        }

        void ChangeVanillaSpecials()
        {
            if (huntressUltProtection)
            {
                On.EntityStates.Huntress.BaseArrowBarrage.OnEnter += AddHuntressUltProtection;
                On.EntityStates.Huntress.BaseArrowBarrage.OnExit += RemoveHuntressUltProtection;
            }

            SharedUtilsPlugin.LoadAsync<SkillDef>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_Base_Huntress.HuntressBodyArrowRain_asset, (arrowRain) =>
            {
                arrowRain.baseRechargeInterval = arrowRainCooldown;
            });
            SurvivorTweaksPlugin.LoadAsync<GameObject>(RoR2BepInExPack.GameAssetPaths.Version_1_39_0.RoR2_Base_Huntress.HuntressArrowRain_prefab, (arrowRainPrefab) =>
            {
                ArrowRain.arrowRainRadius = arrowRainRadius;

                ProjectileDotZone arrowRainDotZone = arrowRainPrefab.GetComponent<ProjectileDotZone>();
                if (arrowRainDotZone != null)
                {
                    arrowRainDotZone.damageCoefficient = arrowRainDamageCoeffPerSecond / (2.2f * arrowRainHitFrequency);
                    arrowRainDotZone.resetFrequency = arrowRainHitFrequency;
                    arrowRainDotZone.overlapProcCoefficient = arrowRainProcCoeff;
                    arrowRainDotZone.lifetime = arrowRainLifetime;
                }
            });
            On.EntityStates.Huntress.ArrowRain.OnEnter += BuffArrowRain;
            LanguageAPI.Add("HUNTRESS_SPECIAL_DESCRIPTION", $"<style=cIsUtility>Teleport</style> into the sky. " +
                $"Target an area to rain arrows, <style=cIsUtility>slowing</style> all enemies and " +
                $"dealing <style=cIsDamage>{Tools.ConvertDecimal(arrowRainDamageCoeffPerSecond)} damage per second</style>.");

            SharedUtilsPlugin.LoadAsync<SkillDef>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_Base_Huntress.AimArrowSnipe_asset, (ballista) =>
            {
                ballista.baseRechargeInterval = ballistaCooldown;
                if (ballistaSlayer)
                    ballista.keywordTokens = new string[] { "KEYWORD_SLAYER" };
            });
            On.EntityStates.GenericBulletBaseState.OnEnter += BallistaBuff;
            if(ballistaSlayer)
                On.EntityStates.Huntress.Weapon.FireArrowSnipe.ModifyBullet += BallistaDamageType;
            LanguageAPI.Add("HUNTRESS_SPECIAL_ALT1_DESCRIPTION", 
                (ballistaSlayer == true ? $"<style=cIsDamage>Slayer</style>. " : "") +
                $"<style=cIsUtility>Teleport</style> backwards into the sky. " +
                $"Fire up to <style=cIsDamage>3</style> energy bolts, " +
                $"dealing <style=cIsDamage>3x{Tools.ConvertDecimal(ballistaDamageCoefficient)} damage</style>.");
        }

        private void BallistaDamageType(On.EntityStates.Huntress.Weapon.FireArrowSnipe.orig_ModifyBullet orig, FireArrowSnipe self, BulletAttack bulletAttack)
        {
            orig(self, bulletAttack);
            bulletAttack.damageType.damageType |= DamageType.BonusToLowHealth;
        }

        private void AddHuntressUltProtection(On.EntityStates.Huntress.BaseArrowBarrage.orig_OnEnter orig, BaseArrowBarrage self)
        {
            orig(self);
            if (NetworkServer.active && self.characterBody)
            {
                self.characterBody.AddBuff(RoR2Content.Buffs.SmallArmorBoost);
            }
        }

        private void RemoveHuntressUltProtection(On.EntityStates.Huntress.BaseArrowBarrage.orig_OnExit orig, BaseArrowBarrage self)
        {
            orig(self);
            if (NetworkServer.active && self.characterBody && self.characterBody.HasBuff(RoR2Content.Buffs.SmallArmorBoost))
            {
                self.characterBody.RemoveBuff(RoR2Content.Buffs.SmallArmorBoost);
            }
        }

        private void BallistaBuff(On.EntityStates.GenericBulletBaseState.orig_OnEnter orig, EntityStates.GenericBulletBaseState self)
        {
            if(self is FireArrowSnipe)
            {
                self.damageCoefficient = ballistaDamageCoefficient;
                self.procCoefficient = ballistaProcCoefficient;
            }
            orig(self);
        }

        private void BuffArrowRain(On.EntityStates.Huntress.ArrowRain.orig_OnEnter orig, EntityStates.Huntress.ArrowRain self)
        {
            ArrowRain.arrowRainRadius = arrowRainRadius;
            orig(self);
        }
    }
}
