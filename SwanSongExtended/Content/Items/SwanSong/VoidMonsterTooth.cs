using BepInEx.Configuration;
using R2API;
using RoR2;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using SwanSongExtended.Modules;
using static RainrotSharedUtils.Styling;
using static MoreStats.OnHit;

using RoR2.Items;
using UnityEngine.Networking;

[assembly: HG.Reflection.SearchableAttribute.OptIn]
namespace SwanSongExtended.Items
{
    public class VoidMonsterTooth : ItemBase<VoidMonsterTooth>
    {
        public override bool isEnabled => true;
        public override AssetBundle assetBundle => SwanSongPlugin.mainAssetBundle;
        public override string ConfigName => "Items : Beans";
        public static int maxBuffs = 10;
        public static float buffDuration = 3f;

        public static int baseHeal = 2;
        public static int buffHeal = 2;
        public static float buffHealStack = 2f;

        public static BuffDef beansHealBuff;
        public override string ItemName => "A Terrible Omen of Times To Come";

        public override string ItemLangTokenName => "BORBOBAKEDBEANS";

        public override string ItemPickupDesc => "Heal instantly on kill. Rapid kills heal for more. Corrupts all Monster Tooth Necklaces.";

        public override string ItemFullDescription => $"On killing an enemy, <style=cIsHealing>heal for {baseHeal} health</style>." +
            $"Also gain a <style=cIsUtility>temporary buff</style> that increases this healing by <style=cIsHealing>{buffHeal}</style> " +
            $"<style=cStack>(+{buffHeal} per stack)</style>, " +
            $"up to <style=cIsUtility>{maxBuffs}</style> times, for {UtilityColor($"{buffDuration}s")}. " +
            $"Corrupts all Monster Tooth Necklaces.";

        public override string ItemLore => "There's nothing inside.";

        public override ItemTier Tier => ItemTier.VoidTier1;
        public override ItemTag[] ItemTags => new ItemTag[] { ItemTag.Healing, ItemTag.AIBlacklist, ItemTag.OnKillEffect };

        public override GameObject ItemModel => LoadDropPrefab("mdlBeans");// assetBundle.LoadAsset<GameObject>(CommonAssets.dropPrefabsPath + "Item/Beans.prefab");

        public override Sprite ItemIcon => LoadItemIcon("texIconBeans");// assetBundle.LoadAsset<Sprite>(CommonAssets.iconsPath + "Item/texIconBeans.png");

        public override ItemDisplayRuleDict CreateItemDisplayRules()
        {
            return null;
        }
        public override void Init()
        {
            beansHealBuff = Content.CreateAndAddBuff(
                "bdBeansHealingCombo",
                Resources.Load<Sprite>("textures/bufficons/texBuffMedkitHealIcon"),
                Color.yellow,
                true, false);
            base.Init();
        }
        public override void PostInit()
        {
            base.PostInit();
            AddVoidItemRelationship(RoR2BepInExPack.GameAssetPathsBetter.RoR2_Base_Tooth.Tooth_asset);
        }

        public override void Hooks()
        {
            GetHitBehavior += BeansOnHit;
            GlobalEventManager.onDeathProcServer += BeansOnKill;
        }

        private void BeansOnHit(CharacterBody attackerBody, DamageInfo damageInfo, CharacterBody victimBody)
        {
            if (!NetworkServer.active)
                return;
            if (damageInfo.damageType.IsDamageSourceSkillBased == false)
                return;
            attackerBody.SetTimedBuffDurationIfPresent(beansHealBuff, buffDuration, true);
        }

        private void BeansOnKill(DamageReport damageReport)
        {
            CharacterBody attackerBody = damageReport.attackerBody;

            int itemCount = GetCount(attackerBody);
            if (itemCount <= 0)
                return;

            int buffCount = attackerBody.GetBuffCount(beansHealBuff);
            float healAmt = baseHeal + (GetStackValue(buffHeal, buffHealStack, itemCount) * buffCount);

            attackerBody.healthComponent.Heal(healAmt, damageReport.damageInfo.procChainMask);

            if(buffCount < maxBuffs)
                attackerBody.AddTimedBuff(beansHealBuff, buffDuration);
        }
    }
}
