using R2API;
using RoR2;
using RoR2.Orbs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using static MoreStats.OnHit;
using static RainrotSharedUtils.Status.ShockUtilsModule;
using static RainrotSharedUtils.Styling;

namespace SwanSongExtended.Items
{
    public class AoeOnShock : ItemBase<AoeOnShock>
    {
        public static ModdedProcType AoeOnShockProc;
        public static float damageBonusBase = 1f;
        public static float damageBonusStack = 1f;
        public static float arcTotalDamageBase = 1f;
        public static float arcTotalDamageStack = 0f;
        public static float arcRange = 8f;
        public static float arcProcCoefficient = 0.5f;
        public static float upgradedShockThreshold = 0.2f;
        public static GameObject laserOrbEffect;
        public override string ItemName => "Citrine Fleece";

        public override string ItemLangTokenName => "AOEONSHOCK";

        public override string ItemPickupDesc => "Electricity escapeth!";//"Shock full health enemies. Hitting shocked enemies creates arcing plasma.";

        public override string ItemFullDescription => $"Hitting an enemy who is at {DamageColor("full health")} causes them to be {DamageColor("Shocked")} for up to {DamageColor("5s")}. " +
            $"Damage dealt to {DamageColor("Shocked")} enemies is increased by " +
            $"{DamageColor(damageBonusBase.AsPercent())} {StackText($"+{damageBonusStack.AsPercent()}")} and arcs to a nearby enemy for " +
            $"{DamageColor(arcTotalDamageBase.AsPercent() + " TOTAL damage")}. Damage required to break Shock increased to {HealthColor(upgradedShockThreshold.AsPercent())} of enemy maximum health.";

        public override string ItemLore => "";

        public override ItemTier Tier => ItemTier.Tier3;

        public override ItemTag[] ItemTags => new ItemTag[] { ItemTag.Damage, ItemTag.BrotherBlacklist, ItemTag.AIBlacklist };

        public override GameObject ItemModel => LoadDropPrefab("PickupAoeOnShock");

        public override Sprite ItemIcon => LoadItemIcon("texIconAoeOnShock");

        public override ItemDisplayRuleDict CreateItemDisplayRules()
        {
            return null;
        }
        public override void Init()
        {
            UseShockChanges = true;
            shockForceExitFractionUpgraded = upgradedShockThreshold;
            GetShockUpgrade += AoeOnShock_GetShockUpgrade;
            AoeOnShockProc = ProcTypeAPI.ReserveProcType();
            base.Init();
            ///this wont work lol
            //if (SwanSongPlugin.procSolverInstalled)
            //{
            //    ProcSolver.ProcSolverPlugin.exemptProcTypes |= (1 << (int)AoeOnShockProc);
            //}
        }

        private bool AoeOnShock_GetShockUpgrade(SetStateOnHurt sender, CharacterBody victimBody, CharacterBody attackerBody)
        {
            int count = GetCount(attackerBody);
            if(count > 0)
            {
                return true;
            }
            return false;
        }

        private void AoeOnShock_GetDamageBehavior(HealthComponent victimHealthComponent, CharacterBody attackerBody, DamageInfo damageInfo, bool sureProc, ref float localDamage)
        {
            int count = GetCount(attackerBody);
            if (count <= 0)
                return;

            if (victimHealthComponent.body.HasBuff(RainrotSharedUtils.Assets.shockMarker) || damageInfo.damageType.damageType.HasFlag(DamageType.Shock5s) || damageInfo.procChainMask.HasModdedProc(AoeOnShockProc))
            {
                float damageBonus = GetStackValue(damageBonusBase, damageBonusStack, count);
                if (damageBonus <= 0)
                    return;
                localDamage *= 1 + damageBonus;
            }
        }

        public override void Hooks()
        {
            On.RoR2.HealthComponent.TakeDamageProcess += HealthComponent_TakeDamageProcess;
            GetDamageBehavior += AoeOnShock_GetDamageBehavior;
            GetHitBehavior += AoeOnShock_GetHitBehavior;
        }

        private void AoeOnShock_GetHitBehavior(CharacterBody attackerBody, DamageInfo damageInfo, CharacterBody victimBody)
        {
            if (damageInfo.procChainMask.HasModdedProc(AoeOnShockProc) && damageInfo.damageType.IsDamageSourceSkillBased == false)
                return;

            bool victimCanBeStunned = victimBody.TryGetComponent(out SetStateOnHurt ssoh) && ssoh.canBeStunned;
            if (victimCanBeStunned ? victimBody.HasBuff(RainrotSharedUtils.Assets.shockMarker) == false : victimBody.healthComponent.healthFraction < 0.9f)
                return;

            Debug.Log("Attacking shocked target!");
            int stack = GetCount(attackerBody);
            if (stack <= 0)
                return;

            if (SwanSongPlugin.procSolverInstalled && SwanSongPlugin.GetProcRate(damageInfo) <= 0)
            {
                damageInfo.procChainMask.AddModdedProc(AoeOnShockProc);
                return;
            }

            SphereSearch sphereSearch = new SphereSearch
            {
                mask = LayerIndex.entityPrecise.mask,
                origin = damageInfo.position,
                queryTriggerInteraction = QueryTriggerInteraction.Collide,
                radius = AoeOnCrit.bounceRange
            };

            TeamMask teamMask = TeamMask.GetEnemyTeams(TeamIndex.Player);

            List<HurtBox> hurtBoxesList = new List<HurtBox>();

            sphereSearch
                .RefreshCandidates()
                .FilterCandidatesByHurtBoxTeam(teamMask)
                .FilterCandidatesByDistinctHurtBoxEntities()
                .GetHurtBoxes(hurtBoxesList);
            if (hurtBoxesList.Count <= 0)
                return;

            hurtBoxesList = hurtBoxesList
                .Where((hurtBox) => hurtBox.healthComponent != damageInfo.inflictedHurtbox.healthComponent)// && hurtBox.healthComponent.body.HasBuff(RainrotSharedUtils.Assets.shockMarker) == false)
                .OrderBy((hurtBox) => (hurtBox.transform.position - damageInfo.position).sqrMagnitude)
                .ToList();
            if (hurtBoxesList.Count <= 0)
                return;

            int index = 0;// UnityEngine.Random.RandomRangeInt(0, hurtBoxesList.Count);
            HurtBox target = hurtBoxesList[index];

            float damageCoefficient = AoeOnShock.arcTotalDamageBase + AoeOnShock.arcTotalDamageStack * (stack - 1);
            int bounces = 1;
            // |  ||
            // |, |_
            float loss = 1;

            LightningOrb chainGunOrb = new LightningOrb();
            chainGunOrb.lightningType = LightningOrb.LightningType.Loader;
            chainGunOrb.damageValue = damageInfo.damage * damageCoefficient;
            chainGunOrb.isCrit = damageInfo.crit;
            chainGunOrb.teamIndex = TeamComponent.GetObjectTeam(attackerBody.gameObject);
            chainGunOrb.attacker = attackerBody.gameObject;
            chainGunOrb.procCoefficient = damageInfo.procCoefficient * arcProcCoefficient;
            chainGunOrb.procChainMask = damageInfo.procChainMask;
            chainGunOrb.procChainMask.AddModdedProc(AoeOnShockProc);
            chainGunOrb.origin = damageInfo.position;
            chainGunOrb.target = target;
            chainGunOrb.speed = 50f;
            chainGunOrb.bouncesRemaining = bounces - 1;
            chainGunOrb.range = AoeOnShock.arcRange;
            chainGunOrb.damageCoefficientPerBounce = loss;// AoeOnCrit.lastBounceDamageMultiplier;
            chainGunOrb.bouncedObjects = new List<HealthComponent>() { damageInfo.inflictedHurtbox.healthComponent };
            chainGunOrb.targetsToFindPerBounce = 1;
            chainGunOrb.canBounceOnSameTarget = false;
            chainGunOrb.damageColorIndex = DamageColorIndex.Item;
            chainGunOrb.damageType = new DamageTypeCombo(DamageType.Generic, DamageTypeExtended.Electrical, DamageSource.NoneSpecified);
            OrbManager.instance.AddOrb(chainGunOrb);
        }

        private void HealthComponent_TakeDamageProcess(On.RoR2.HealthComponent.orig_TakeDamageProcess orig, HealthComponent self, DamageInfo damageInfo)
        {
            if (damageInfo.attacker && damageInfo.attacker.TryGetComponent(out CharacterBody body))
            {
                int count = GetCount(body);
                if (count > 0)
                {
                    bool isFullHealth = self.combinedHealth >= self.fullCombinedHealth;
                    bool isInShockState = self.body.HasBuff(RainrotSharedUtils.Assets.shockMarker);
                    if (isFullHealth)
                    {
                        if(damageInfo.damageType.damageType.HasFlag(DamageType.Shock5s) == false)
                        {
                            damageInfo.damageType |= DamageType.Shock5s;
                        }

                        isFullHealth = true;
                    }
                    if((isFullHealth || isInShockState))
                    {
                        //if(self.TryGetComponent(out SetStateOnHurt ssoh) && ssoh.canBeStunned)
                        //{
                        //    if (damageInfo.procChainMask.HasModdedProc(AoeOnShockProc) == false)
                        //    {
                        //        damageInfo.procChainMask.AddModdedProc(AoeOnShockProc);
                        //    }
                        //}
                        damageInfo.damageType.damageTypeExtended |= DamageTypeExtended.Electrical;
                    }
                }
            }
            orig(self, damageInfo);
        }
    }
}
