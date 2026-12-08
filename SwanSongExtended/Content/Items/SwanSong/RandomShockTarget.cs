using R2API;
using RoR2;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using static RainrotSharedUtils.Status.ShockUtilsModule;

using RoR2.Items;
using UnityEngine.Networking;
using RainrotSharedUtils;
using System.Linq;
using SwanSongExtended.Changes.ReworksNew;
using static R2API.RecalculateStatsAPI;
using SwanSongExtended.Modules;
using UnityEngine.AddressableAssets;
using static RainrotSharedUtils.Styling;
using RainrotSharedUtils.Status;
using EntityStates.Drone.Command;
using RoR2.Orbs;

[assembly: HG.Reflection.SearchableAttribute.OptIn]
namespace SwanSongExtended.Items
{
    public class RandomShockTarget : ItemBase<RandomShockTarget>
    {
        public static BuffDef randomShockBuff;

        public static float buffDurationBase = 5f;
        public static float buffDurationStack = 0f;
        public static float shockInterval = 10f;
        public static float shockDuration = 5f;
        public static float aspdBase = 0.2f;
        public static float aspdStack = 0.2f;
        public static float mspdBase = 0.2f;
        public static float mspdStack = 0.2f;
        public static float buffRange = 35f;

        public override string ItemName => "Static Satellite";

        public override string ItemLangTokenName => "RANDOMSHOCKTARGET";

        public override string ItemPickupDesc => "Periodically cause a Shocking discharge. Breaking shock increases attack speed and movement speed.";

        public override string ItemFullDescription => $"Once every {UtilityColor($"{shockInterval}s")}, cause an electric {DamageColor("discharge")} " +
            $"that {DamageColor("Shocks")} a nearby enemy for {DamageColor($"{shockDuration}s")}. " +
            $"Dealing more than {HealthColor(ShockUtilsModule.shockForceExitFraction.AsPercent())} of its maximum health in damage breaks the stun, granting you increased " +
            $"{DamageColor("attack speed")} by {DamageColor(aspdBase.AsPercent())} {StackText($"+{aspdStack.AsPercent()}")} " +
            $"and {UtilityColor("movement speed")} by {UtilityColor(aspdBase.AsPercent())} {StackText($"+{aspdStack.AsPercent()}")} " +
            $"for {UtilityColor($"{buffDurationBase}s")}.";

        public override string ItemLore => "";

        public override ItemTier Tier => ItemTier.Tier1;

        public override ItemTag[] ItemTags => new ItemTag[] { ItemTag.Damage, ItemTag.AIBlacklist, ItemTag.Technology };

        public override GameObject ItemModel => LoadDropPrefab("PickupRandomShockTarget");

        public override Sprite ItemIcon => LoadItemIcon("texIconRandomShockTarget");

        public override void Init()
        {
            base.Init();
            UseShockChanges = true;
            randomShockBuff = Content.CreateAndAddBuff("bdRandomShockBreak", Addressables.LoadAssetAsync<Sprite>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_Base_ShockNearby.texBuffTeslaIcon_tif).WaitForCompletion(), Color.cyan, false, false);
        }
        public override ItemDisplayRuleDict CreateItemDisplayRules()
        {
            return null;
        }

        public override void Hooks()
        {
            OnShockBreak += ShockBuffOnShockBreak;
            GetStatCoefficients += ShockStats;
        }

        private void ShockStats(CharacterBody sender, StatHookEventArgs args)
        {
            if (sender.HasBuff(randomShockBuff) == false)
                return;
            int count = GetCount(sender);
            if (count <= 0)
                return;
            args.attackSpeedMultAdd += GetStackValue(aspdBase, aspdStack, count);
            args.moveSpeedMultAdd += GetStackValue(mspdBase, mspdStack, count);
        }

        private void ShockBuffOnShockBreak(CharacterBody victim, CharacterBody lastAttacker, float damageTaken)
        {
            if (NetworkServer.active == false)
                return;
            Debug.Log("Shock break");
            IEnumerable<TeamComponent> recipients = TeamComponent.GetTeamMembers(lastAttacker.teamComponent.teamIndex);
            CheckAndGrant(lastAttacker);

            float radiusSqr = buffRange * buffRange;
            foreach (TeamComponent other in recipients)
            {
                if (other != lastAttacker.teamComponent
                    && (other.transform.position - victim.corePosition).sqrMagnitude <= radiusSqr)
                {
                    CheckAndGrant(other.body);
                }
            }

            void CheckAndGrant(CharacterBody recipient)
            {
                int count = GetCount(recipient);
                if (count <= 0)
                    return;
                float duration = GetStackValue(buffDurationBase, buffDurationStack, count);
                recipient.AddTimedBuff(randomShockBuff, duration);
            }
        }
    }
    public class RandomShockBehavior : BaseItemBodyBehavior
    {
        [ItemDefAssociation(useOnServer = true, useOnClient = false)]
        private static ItemDef GetItemDef() => RandomShockTarget.GetItem();

        Vector3 shockOrigin => body.corePosition;
        float countdown = 0;
        void OnEnable()
        {
            countdown = RandomShockTarget.shockInterval;
        }
        void OnDisable()
        {

        }

        void FixedUpdate()
        {
            countdown -= Time.fixedDeltaTime;
            if (countdown > 0)
                return;
            countdown = RandomShockTarget.shockInterval;

            if (CommandBombardment.muzzleFlashPrefab != null)
            {
                EffectManager.SimpleEffect(CommandBombardment.muzzleFlashPrefab, shockOrigin, Util.QuaternionSafeLookRotation(UnityEngine.Random.insideUnitSphere), true);
            }

            SphereSearch sphereSearch = new SphereSearch
            {
                mask = LayerIndex.entityPrecise.mask,
                origin = body.transform.position,
                queryTriggerInteraction = QueryTriggerInteraction.Collide,
                radius = RandomShockTarget.buffRange
            };

            TeamMask teamMask = TeamMask.GetEnemyTeams(body.teamComponent.teamIndex);
            List<HurtBox> hurtBoxesList = new List<HurtBox>();

            sphereSearch
                .RefreshCandidates()
                .FilterCandidatesByHurtBoxTeam(teamMask)
                .FilterCandidatesByDistinctHurtBoxEntities()
                .GetHurtBoxes(hurtBoxesList);
            Util.ShuffleList(hurtBoxesList);
            hurtBoxesList = hurtBoxesList.OrderBy(x => 
                    (RandomBarrierTarget.IsHighlighted(x.healthComponent.body) || HappyMask.IsHaunted(x.healthComponent.body))
                ? 0 : 1).ToList();

            int hurtBoxCount = hurtBoxesList.Count;
            for (int i = 0; i < hurtBoxCount; i++)
            {
                HealthComponent healthComponent = hurtBoxesList[i].healthComponent;
                CharacterBody enemyBody = healthComponent.body;

                if (!enemyBody || enemyBody.HasBuff(RainrotSharedUtils.Assets.shockMarker) || enemyBody.bodyFlags.HasFlag(CharacterBody.BodyFlags.Buddha) || enemyBody.IsInvincible())
                {
                    continue;
                }

                if (enemyBody.healthComponent.TryGetComponent(out SetStateOnHurt ssoh) && ssoh.canBeStunned)
                {
                    CommandBombardment.BombardmentOrb bombardmentOrb = new CommandBombardment.BombardmentOrb();
                    bombardmentOrb.orbEffect = CommandBombardment.orbEffectPrefab;
                    bombardmentOrb.damageValue = 1;
                    bombardmentOrb.isCrit = false;
                    bombardmentOrb.teamIndex = body.teamComponent.teamIndex;
                    bombardmentOrb.attacker = body.gameObject;
                    bombardmentOrb.procCoefficient = 1;
                    bombardmentOrb.procChainMask = default(ProcChainMask);
                    bombardmentOrb.origin = shockOrigin;
                    bombardmentOrb.target = hurtBoxesList[i];
                    bombardmentOrb.speed = 200f;
                    bombardmentOrb.bouncesRemaining = 0;
                    bombardmentOrb.range = RandomShockTarget.buffRange;
                    bombardmentOrb.damageCoefficientPerBounce = 1;// AoeOnCrit.lastBounceDamageMultiplier;
                    bombardmentOrb.bouncedObjects = new List<HealthComponent>() { healthComponent };
                    bombardmentOrb.damageColorIndex = DamageColorIndex.Item;
                    bombardmentOrb.damageType = new DamageTypeCombo(DamageType.Shock5s | DamageType.Silent, DamageTypeExtended.Electrical, DamageSource.NoneSpecified);
                    OrbManager.instance.AddOrb(bombardmentOrb);

                    //ShockUtilsModule.SetShockWithUpgrade(ssoh, enemyBody, body, RandomShockTarget.shockDuration);
                    //ssoh.SetShock(RandomShockTarget.shockDuration);
                    break;
                }
                else
                {
                    hurtBoxesList.Remove(hurtBoxesList[i]);
                    hurtBoxCount--;
                }
            }
        }
    }
}
