using BepInEx.Configuration;
using R2API;
using RoR2;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using HarmonyLib;
using EntityStates.Bandit2;
using UnityEngine.AddressableAssets;
using RoR2.Projectile;
using UnityEngine.Networking;
using RoR2.ExpansionManagement;
using JumpRework;
using static MoreStats.StatHooks;
using static MoreStats.JumpAPI;
using SwanSongExtended.Modules;
using RoR2.Items;
using MoreStats;
using R2API.Networking.Interfaces;
using R2API.Networking;

[assembly: HG.Reflection.SearchableAttribute.OptIn]

namespace SwanSongExtended.Items
{
    public class SyncFart : INetMessage
    {
        GameObject senderObject;
        float radius;
        public SyncFart()
        {
        }
        public SyncFart(GameObject senderObject, float radius)
        {
            this.senderObject = senderObject;
            this.radius = radius;
        }

        public void Serialize(NetworkWriter writer)
        {
            writer.Write(this.senderObject);
            writer.Write((double)this.radius);
        }
        public void Deserialize(NetworkReader reader)
        {
            this.senderObject = reader.ReadGameObject();
            this.radius = (float)reader.ReadDouble();
        }

        public void OnReceived()
        {
            if (!NetworkServer.active)
                return;
            CharacterBody attacker = senderObject.GetComponent<CharacterBody>();
            int stack = BottleFart.instance.GetCount(attacker);
            float damageCoefficient = attacker.damage * ItemBase.GetStackValue(BottleFart.fartBaseDamageCoefficient, BottleFart.fartStackDamageCoefficient, stack);
            bool crit = Util.CheckRoll(attacker.crit, attacker.master);

            BlastAttack blastAttack = new BlastAttack();
            blastAttack.radius = radius;
            blastAttack.procCoefficient = BottleFart.fartZoneProcCoefficient;
            blastAttack.position = senderObject.transform.position;
            blastAttack.attacker = senderObject;
            blastAttack.crit = crit;
            blastAttack.baseDamage = damageCoefficient;
            blastAttack.falloffModel = BlastAttack.FalloffModel.None;
            blastAttack.damageType = new DamageTypeCombo(DamageType.CrippleOnHit, DamageTypeExtended.Generic, DamageSource.NoneSpecified);
            blastAttack.baseForce = StealthMode.blastAttackForce;
            blastAttack.teamIndex = TeamComponent.GetObjectTeam(blastAttack.attacker);
            blastAttack.attackerFiltering = AttackerFiltering.NeverHitSelf;
            blastAttack.Fire();

            FireProjectileInfo fireProjectileInfo = new FireProjectileInfo();
            fireProjectileInfo.owner = attacker.gameObject;
            fireProjectileInfo.crit = crit;
            fireProjectileInfo.position = attacker.footPosition;
            fireProjectileInfo.projectilePrefab = BottleFart.fartZone;
            fireProjectileInfo.damage = damageCoefficient;

            ProjectileManager.instance.FireProjectile(fireProjectileInfo);
        }
    }
    public class BottleFart : ItemBase<BottleFart>
    {
        public override int loadOrder => 1;
        public override bool GetPrerequisites()
        {
            return BottleCloud.GetBottleCloudConfig();
        }
        public override string ConfigName => "Items : Fart In A Jar";
        public static GameObject fartZone;
        public static GameObject novaEffectPrefab = null;// LegacyResourcesAPI.Load<GameObject>("prefabs/effects/JellyfishNova");
        public static BuffDef fartReadyBuff;
        public static BuffDef fartNotReadyBuff;
        public static bool fartReadyBuffHidden = false;
        public static bool fartNotReadyBuffHidden = false;
        internal static float smokeBombRadius = 11f;
        internal static float smokeBombRadiusStack = 0f;
        public static float fartBaseDamageCoefficient = 2f;
        public static float fartStackDamageCoefficient = 1f;
        public static float fartZoneProcCoefficient => (1 / fartZoneResetFrequency) / (3); //3 is the base duration of cripple proc, this makes it the minimum proc coefficient for constant cripple
        public static float fartZoneDuration = 4f; //7
        public static float fartZoneResetFrequency = 3f;
        public static int fartCooldown = 4;

        public static float verticalBonusOnFartJump = 0.15f;

        public override ExpansionDef RequiredExpansion => SwanSongPlugin.expansionDefSS2;
        public override string ItemName => "Quarantined Contaminant";//"Sealed Pestilence";

        public override string ItemLangTokenName => "FARTBOTTLE";

        public override string ItemPickupDesc => "Double jumping near enemies cripples and damages them. " +
            "<style=cIsVoid>Corrupts all Cloud In A Bottles.</style>";

        public override string ItemFullDescription => $"Gain an air jump charge. While ready, " +
            $"air jumping within <style=cIsUtility>{smokeBombRadius}m</style> of an enemy " +
            $"produces a <style=cIsDamage>toxic gas</style>, dealing " +
            $"<style=cIsDamage>{Tools.ConvertDecimal(fartBaseDamageCoefficient)}</style> base damage " +
            $"<style=cStack>(+{Tools.ConvertDecimal(fartStackDamageCoefficient)} per stack)</style> per second " +
            $"and Crippling enemies within. " +
            $"Cannot be reactivated for <style=cIsUtility>{fartCooldown}</style>s. " +
            $"<style=cIsVoid>Corrupts all Cloud In A Bottles.</style>";

        public override string ItemLore => "";

        public override ItemTier Tier => ItemTier.VoidTier1;

        public override ItemTag[] ItemTags => new ItemTag[] { ItemTag.Utility, ItemTag.AIBlacklist };

        public override GameObject ItemModel => LoadDropPrefab("mdlBottleFart");

        public override Sprite ItemIcon => LoadItemIcon("texIconBottleFart");

        public override ItemDisplayRuleDict CreateItemDisplayRules()
        {
            return null;
        }
        public override void Init()
        {
            NetworkingAPI.RegisterMessageType<SyncFart>();
            fartReadyBuff = Content.CreateAndAddBuff(
                "bdCloudReady",
                Addressables.LoadAssetAsync<Sprite>("RoR2/Base/Common/texBuffGenericShield.tif").WaitForCompletion(),
                Color.magenta, false, false);
            fartNotReadyBuff = Content.CreateAndAddBuff(
                "bdCloudNotReady",
                Addressables.LoadAssetAsync<Sprite>("RoR2/Base/Common/texBuffGenericShield.tif").WaitForCompletion(),
                Color.grey, true, true);
            fartReadyBuff.isHidden = fartReadyBuffHidden;
            fartNotReadyBuff.isHidden = fartNotReadyBuffHidden;
            fartNotReadyBuff.isCooldown = true;
            SwanSongPlugin.LoadAsync<GameObject>(RoR2BepInExPack.GameAssetPaths.Version_1_39_0.RoR2_Base_MiniMushroom.SporeGrenadeProjectileDotZone_prefab, CreateProjectile);
            base.Init();
        }
        public override void PostInit()
        {
            base.PostInit();
            AddVoidItemRelationship(BottleCloud.instance.ItemsDef);
        }
        public override void Hooks()
        {
            OnConditionalJumpUrgent += FartOnNearby;
        }

        private bool FartOnNearby(CharacterMotor sender, bool jumpIgnoredRequirements)
        {
            CharacterBody body = sender.body;
            if (!GetCloudReady(body))
                return false;

            float radius = GetFartRadius(body);
            List<HurtBox> hurtboxBuffer = BottleCloud.GetEnemiesWithinRadius(body.teamComponent.teamIndex, radius, body.corePosition);
            if (hurtboxBuffer.Count <= 0)
                return false;
            hurtboxBuffer.Clear();

            JumpAPI.ProposeJumpPowerBonusForCurrentJump(vBonus: BottleCloud.verticalBonusOnCloudJump);

            SetCloudCooldown(body, fartCooldown);

            CreateFartCloud(body, radius, hurtboxBuffer);

            return true;
        }

        private static float GetFartRadius(CharacterBody body)
        {
            return smokeBombRadius;
            int stack = body.inventory.GetItemCountEffective(BottleFart.instance.ItemsDef);

            return smokeBombRadius + smokeBombRadiusStack * (stack - 1);
        }
        private static bool GetCloudReady(CharacterBody body)
        {
            if (body.inventory == null || body.inventory.GetItemCountEffective(BottleFart.instance.ItemsDef) <= 0)
                return false;
            return body.HasBuff(fartReadyBuff);
        }

        private static void SetCloudCooldown(CharacterBody body, int duration)
        {
            if (!NetworkServer.active)
                return;

            if (body.HasBuff(fartReadyBuff))
                body.RemoveBuffAuthority(fartReadyBuff.buffIndex);

            int buffCount = body.GetBuffCount(fartNotReadyBuff);
            for (int i = buffCount + 1; i <= duration; i++)
            {
                body.AddTimedBuffAuthority(fartNotReadyBuff.buffIndex, i);
            }
        }

        private void CreateProjectile(GameObject mushroomGas)
        {
            fartZone = mushroomGas.InstantiateClone("FartJarGas", true);

            fartZone.transform.localScale = Vector3.one * smokeBombRadius / 6;

            ProjectileDotZone pdz = fartZone.GetComponent<ProjectileDotZone>();
            if (pdz)
            {
                pdz.resetFrequency = fartZoneResetFrequency;
                pdz.damageCoefficient = 1 / fartZoneResetFrequency;
                
                pdz.overlapProcCoefficient = fartZoneProcCoefficient; 
                pdz.lifetime = fartZoneDuration;
            }

            ProjectileDamage dmg = fartZone.GetComponent<ProjectileDamage>();
            if(dmg != null)
                dmg.damageType = DamageType.CrippleOnHit;

            Transform fx = fartZone.transform.GetChild(0);
            if(fx != null)
            {
                Transform hitBox1 = fx.GetChild(1);
                hitBox1.localScale = new Vector3(1.41f, 1, 1.41f);
                Transform hitBox2 = fx.GetChild(2);
                hitBox2.localScale = new Vector3(1.41f, 1, 1.41f);
            }
        }


        internal static void CreateFartCloud(CharacterBody attacker, float radius, List<HurtBox> victims)
        {
            if (fartZone == null)
                return;
            new SyncFart(attacker.gameObject, radius).Send(R2API.Networking.NetworkDestination.Server);
        }
    }

    public class FartBottleBehavior : BaseItemBodyBehavior
    {
        [ItemDefAssociation(useOnServer = true, useOnClient = false)]
        private static ItemDef GetItemDef() => BottleFart.GetItem();

        void OnEnable()
        {
            this.body.AddBuff(BottleFart.fartReadyBuff);
        }
        void OnDisable()
        {
            if (body.HasBuff(BottleFart.fartNotReadyBuff))
            {
                body.ClearTimedBuffs(BottleFart.fartNotReadyBuff);
            }
            if (body.HasBuff(BottleFart.fartReadyBuff))
            {
                body.RemoveBuff(BottleFart.fartReadyBuff);
            }
        }
        private void FixedUpdate()
        {
            bool isBuffed = this.body.HasBuff(BottleFart.fartReadyBuff);
            bool isDebuffed = this.body.HasBuff(BottleFart.fartNotReadyBuff);
            bool isNeither = !isBuffed && !isDebuffed;
            if (isNeither)
            {
                this.body.AddBuff(BottleFart.fartReadyBuff);
            }
            bool isBoth = isBuffed && isDebuffed;
            if (isBoth)
            {
                this.body.RemoveBuff(BottleFart.fartNotReadyBuff);
            }
        }
    }
}
