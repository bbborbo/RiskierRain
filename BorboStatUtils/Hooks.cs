using EntityStates;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using R2API;
using RainrotSharedUtils.Components;
using RainrotSharedUtils.Status;
using RoR2;
using RoR2.Skills;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using static RainrotSharedUtils.SharedUtilsPlugin;

[assembly: HG.Reflection.SearchableAttribute.OptIn]
namespace RainrotSharedUtils
{
    public static class Hooks
    {
        [SystemInitializer(typeof(SkillCatalog))]
        private static void RegisterSkillToElements()
        {
            if (ElementCounter.skillToElementPreLoad == null || ElementCounter.skillToElementPreLoad.Count == 0)
                return;
            foreach(KeyValuePair<SkillDef, ElementCounter.CounterElement> kvp in ElementCounter.skillToElementPreLoad)
            {
                if (kvp.Key == null)
                    continue;
                ElementCounter.skillIndexToElement.Add(kvp.Key.skillIndex, kvp.Value);
            }
            ElementCounter.skillToElementPreLoad.Clear();
        }

        public static void DoHooks()
        {
            On.RoR2.IcicleAuraController.Awake += AuraControllerFix;
            On.RoR2.BuffWard.BuffTeam += ApplyDotWard;
            On.RoR2.Projectile.ProjectileOverlapLimitHits.CountOverlapHits += DecayProjectileOverlapDamage;
            On.RoR2.Projectile.ProjectileOverlapLimitHits.OnEnable += DecayProjectileRecordInitialDamage;
            On.RoR2.SetStateOnHurt.SetCustomState += ApplyShockMarker;
            IL.RoR2.SetStateOnHurt.OnTakeDamageServer += GetUpgradedShock;
            On.EntityStates.ShockState.OnExit += ShockOnBreak;
            On.EntityStates.ShockState.OnEnter += ShockBuffEnter;
            On.RoR2.CharacterMaster.OnBodyStart += ElementCounterOnBodyStart;
            On.RoR2.CharacterMaster.OnBodyDestroyed += ElementCounterOnBodyDestroyed;

            //RoR2.CostTypeCatalog.<Init>g__PayCostItems|6_2
            var method = typeof(CostTypeCatalog)
                .GetMethod("<Init>g__PayCostItems|6_2", (BindingFlags)(-1));
            ILHook doNotThePhoto = new ILHook(method, DoNotThePhoto);
        }

        private static void DoNotThePhoto(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            int currentLoc = 9;
            bool b1 =
                c.TryGotoNext(MoveType.Before, x => x.MatchLdfld<RoR2.CostTypeDef.PayCostContext>(nameof(RoR2.CostTypeDef.PayCostContext.avoidedItemIndex)))
                && c.TryGotoPrev(MoveType.After, x => x.MatchStloc(out currentLoc));
            if (b1 == false)
            {
                SharedUtilsPlugin.DebugBreakpoint(nameof(DoNotThePhoto));
                return;
            }
            c.Emit(OpCodes.Ldloc, currentLoc);
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<ItemIndex, CostTypeDef.PayCostContext, ItemIndex>>((currentIndex, context) =>
            {
                ///this could be optimized with a list of item indices that are DoNotPrint but....
                //if this item is not marked as protected, proceed as normal
                if (IsDoNotPrint(currentIndex) == false || currentIndex == context.avoidedItemIndex)
                    return currentIndex;
                //if this item is marked as protected, treat it like the item being printed as long as there are other items to take
                if (HasEnoughNonRemovableItems(context.activatorInventory, context.cost, context.avoidedItemIndex))
                    return context.avoidedItemIndex;
                return currentIndex;

                bool HasEnoughNonRemovableItems(Inventory inv, int cost, ItemIndex itemIndexToIgnore = ItemIndex.None)
                {
                    int total = 0;
                    ItemDef def = ItemCatalog.GetItemDef(itemIndexToIgnore);
                    ItemTier tier = ItemTier.NoTier;
                    if (def != null)
                        tier = def._itemTierDef?.tier ?? def.tier;
                    foreach (ItemIndex index in inv.itemAcquisitionOrder)
                    {
                        if (index == itemIndexToIgnore)
                            continue;
                        if (inv._disabledItems.Contains(index))
                            continue;
                        ItemDef itemDef = ItemCatalog.GetItemDef(index);
                        if (itemDef.tier != tier)
                            continue;
                        if (IsProtected(itemDef))
                            continue;

                        total += inv.GetItemCountPermanent(index);
                        if (total >= cost)
                            return true;
                    }
                    return false;
                }

                bool IsDoNotPrint(ItemIndex item)
                {
                    return IsProtected(ItemCatalog.GetItemDef(item));
                }
                bool IsProtected(ItemDef item)
                {
                    return item.ContainsTag(PrinterProtection);
                }
            });
            c.Emit(OpCodes.Stloc, currentLoc);
        }

        public static void ElementCounterOnBodyStart(On.RoR2.CharacterMaster.orig_OnBodyStart orig, CharacterMaster self, CharacterBody body)
        {
            if (body.TryGetComponent(out ElementCounter elements))
            {
                elements.OnBodyStart(body);
            }

            orig(self, body);
        }

        public static void ElementCounterOnBodyDestroyed(On.RoR2.CharacterMaster.orig_OnBodyDestroyed orig, CharacterMaster self, CharacterBody body)
        {
            if (body.TryGetComponent(out ElementCounter elements))
            {
                elements.OnBodyEnd();
            }

            orig(self, body);
        }

        private static void DecayProjectileRecordInitialDamage(On.RoR2.Projectile.ProjectileOverlapLimitHits.orig_OnEnable orig, RoR2.Projectile.ProjectileOverlapLimitHits self)
        {
            orig(self);
            if (self is ProjectileOverlapDecayDamage)
            {
                (self as ProjectileOverlapDecayDamage).initialDamageCoefficient = self.projectileOverlapAttack.damageCoefficient;
                (self as ProjectileOverlapDecayDamage).initialProcCoefficient = self.projectileOverlapAttack.overlapProcCoefficient;
            }
        }

        private static void DecayProjectileOverlapDamage(On.RoR2.Projectile.ProjectileOverlapLimitHits.orig_CountOverlapHits orig, RoR2.Projectile.ProjectileOverlapLimitHits self)
        {
            orig(self);
            if(self is ProjectileOverlapDecayDamage)
            {
                ProjectileOverlapDecayDamage decayDamage = self as ProjectileOverlapDecayDamage;
                if (self.hitCount >= self.hitLimit)
                    return;
                self.projectileOverlapAttack.damageCoefficient = decayDamage.initialDamageCoefficient 
                    * decayDamage.firstHitDamageMultiplier * Mathf.Pow(decayDamage.onHitDamageMultiplier, self.hitCount - 1);
                self.projectileOverlapAttack.overlapProcCoefficient = decayDamage.initialProcCoefficient 
                    * decayDamage.firstHitDamageMultiplier * Mathf.Pow(decayDamage.onHitDamageMultiplier, self.hitCount - 1);
            }
        }

        private static void AuraControllerFix(On.RoR2.IcicleAuraController.orig_Awake orig, IcicleAuraController self)
        {
            orig(self);
            if(self.buffWard && self.buffWard is DotWard dotWard)
            {
                dotWard.ownerObject = self.cachedOwnerInfo.gameObject;
                dotWard.ownerBody = self.cachedOwnerInfo.characterBody;
            }
        }

        #region dot ward
        private static void ApplyDotWard(On.RoR2.BuffWard.orig_BuffTeam orig, RoR2.BuffWard self, IEnumerable<RoR2.TeamComponent> recipients, float radiusSqr, Vector3 currentPosition)
        {
            if (!(self is DotWard dotWard))
            {
                orig(self, recipients, radiusSqr, currentPosition);
                return;
            }

            if (!NetworkServer.active)
            {
                return;
            }
            if (dotWard.dotIndex == DotController.DotIndex.None)
            {
                return;
            }

            GameObject owner = dotWard.ownerObject;
            CharacterBody body = dotWard.ownerBody;
            Inventory inv = dotWard.ownerInventory;

            foreach (TeamComponent teamComponent in recipients)
            {
                Vector3 vector = teamComponent.transform.position - currentPosition;
                if (self.shape == BuffWard.BuffWardShape.VerticalTube)
                {
                    vector.y = 0f;
                }
                if (vector.sqrMagnitude <= radiusSqr)
                {
                    CharacterBody component = teamComponent.GetComponent<CharacterBody>();
                    if (component && (!self.requireGrounded || !component.characterMotor || component.characterMotor.isGrounded))
                    {
                        InflictDotInfo inflictDotInfo = new InflictDotInfo
                        {
                            attackerObject = owner,
                            victimObject = component.gameObject,
                            totalDamage = new float?(dotWard.damageCoefficient * body.damage),
                            damageMultiplier = 1f,
                            dotIndex = dotWard.dotIndex,
                            maxStacksFromAttacker = null
                        };

                        if (inv != null)
                            StrengthenBurnUtils.CheckDotForUpgrade(inv, ref inflictDotInfo);

                        DotController.InflictDot(ref inflictDotInfo);
                    }
                }
            }
        }
        #endregion

        #region shock

        private static void ApplyShockMarker(On.RoR2.SetStateOnHurt.orig_SetCustomState orig, SetStateOnHurt self, EntityStateIndex index, InterruptPriority interruptPriority, SetStateOnHurt.CustomStateInfo info)
        {
            if(index == EntityStateCatalog.GetStateIndex(typeof(ShockStateRed)))
            {
                ShockUtilsModule.ApplyShockMarker(self, self.targetStateMachine.GetComponent<CharacterBody>(), info.duration);
            }
            orig(self, index, interruptPriority, info);
        }
        private static void GetUpgradedShock(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            bool b1 = c.TryGotoNext(MoveType.Before,
                x => x.MatchCallOrCallvirt<SetStateOnHurt>(nameof(SetStateOnHurt.SetShock))
                );
            if(b1 == false)
            {
                SharedUtilsPlugin.DebugBreakpoint(nameof(GetUpgradedShock));
                return;
            }
            c.Remove();

            c.Emit(OpCodes.Ldarg_1);
            c.EmitDelegate<Action<SetStateOnHurt, float, DamageReport>>((self, duration, damageReport) => ShockUtilsModule.SetShockWithUpgrade(self, damageReport.victimBody, damageReport.attackerBody, duration));
        }
        private static void ShockOnBreak(On.EntityStates.ShockState.orig_OnExit orig, EntityStates.ShockState self)
        {
            if (ShockUtilsModule.UseShockChanges)
            {
                //entry health fraction
                float damageTaken = self.healthFraction - self.healthComponent.combinedHealthFraction;
                if (damageTaken >= self.healthFractionToForceExit)
                {
                    GameObject lastHitAttacker = self.healthComponent.lastHitAttacker;
                    if (lastHitAttacker != null)
                    {
                        CharacterBody attackerBody = lastHitAttacker.GetComponent<CharacterBody>();
                        if (attackerBody)
                        {
                            if((self.outer.nextState is EntityStates.ShockState) == false)
                                self.characterBody.ClearTimedBuffs(Assets.shockMarker);
                            //Debug.Log("break make spark");
                            //NebulaPickup.CreateBoosterPickup(self.transform.position, attackerBody.teamComponent.teamIndex, RainrotSharedUtils.Assets.sparkBoosterObject, 1);
                            if (ShockUtilsModule.OnShockBreak != null)
                            {
                                ShockUtilsModule.OnShockBreak.Invoke(self.characterBody, attackerBody, damageTaken);
                            }
                        }
                    }
                }
            }
            orig(self);
        }

        private static void ShockHit(On.RoR2.HealthComponent.orig_TakeDamageProcess orig, RoR2.HealthComponent self, RoR2.DamageInfo damageInfo)
        {
            if (ShockUtilsModule.UseShockChanges && damageInfo.damageType.damageType.HasFlag(DamageType.Shock5s))
            {
                //GameObject attacker = damageInfo.attacker;
                self.body.AddTimedBuff(Assets.shockMarker, Assets.shockMarkerDuration);//add authority
            }
            orig(self, damageInfo);
        }


        private static void ShockBuffEnter(On.EntityStates.ShockState.orig_OnEnter orig, EntityStates.ShockState self)
        {
            orig(self);
            if (!ShockUtilsModule.UseShockChanges)
                return;
            float fraction = ShockUtilsModule.shockForceExitFraction;
            if (self is ShockStateRed)
                fraction = ShockUtilsModule.shockForceExitFractionUpgraded;
            self.healthFractionToForceExit = fraction;
        }

        private static void ShockBuffExit(On.EntityStates.ShockState.orig_OnExit orig, EntityStates.ShockState self)
        {
            if (ShockUtilsModule.UseShockChanges && self != null && self.characterBody != null)
            {
                if (self.characterBody.HasBuff(Assets.shockMarker))//it breaks here!
                {
                    HealthComponent hcVictim = self.healthComponent;
                    GameObject attackerObject = hcVictim.lastHitAttacker;
                    if (attackerObject == null)
                    {
                    }
                    else
                    {
                        CharacterBody attacker = attackerObject.GetComponent<CharacterBody>();
                        if (attacker != null)
                        {
                            if (attacker.maxShield > 0 && attacker.healthComponent?.shield != attacker.maxShield)
                            {
                                ShockHeal(attacker.healthComponent);
                            }

                        }
                    }
                }
            }
            //self.characterBody.RemoveBuff(Assets.shockMarker);
            orig(self);
        }
        private static void ShockHeal(HealthComponent attacker)
        {
            if (!attacker.body.HasBuff(Assets.shockHealCooldown))
            {
                float missingShieldPercent = (attacker.body.maxShield - attacker.shield) / attacker.body.maxShield;
                float maxShieldPercent = attacker.body.maxShield / attacker.fullCombinedHealth;
                int cooldownToApply = (int)((maxShieldPercent * missingShieldPercent) * 20);
                for (int i = 0; i < cooldownToApply; i++)
                {
                    attacker.body.AddTimedBuff(Assets.shockHealCooldown, i + 1);
                }
                attacker.ForceShieldRegen(); //the buff runs out slightly before the shockstate does, for some reason. im gonna call it a feature for now
            }
        }
        #endregion
    }
}
