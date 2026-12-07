using R2API;
using RoR2;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

using RoR2.Items;
using SwanSongExtended.Components;
using SwanSongExtended.Modules;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;
using RoR2.Orbs;
using static RainrotSharedUtils.Styling;

[assembly: HG.Reflection.SearchableAttribute.OptIn]
namespace SwanSongExtended.Items
{
    public class LifeSavings : ItemBase<LifeSavings>
    {
        public static ItemDef wadItemDef;
        public static BuffDef wadBuffDef;

        public static string interactionPrompt = "Break the bank?";
        public static string itemCostNotification = "Cha-ching!";
        public static string moneyCostNotification = "Fly little piggy!";

        public static float savingsRateBase = 0.3f;
        public static float savingsRateStack = 0.3f;
        public static float savingsRateReductionPerWad = 0.5f;
        public static int wadBaseValue = 25;
        public static bool hideWad = true;
        public override string ItemName => "Life Savings";

        public override string ItemLangTokenName => "PIGGYBANK";

        public override string ItemPickupDesc => "Put extra gold into savings. Cashed in when attempting a purchase you cant afford.";

        public override string ItemFullDescription => $"Gain {UtilityColor(savingsRateBase.AsPercent())} {StackText($"{savingsRateStack.AsPercent()}")} extra gold, {UtilityColor("stored in savings")}. Turns into {UtilityColor("scrap")} when attempting to purchase an interactable you cannot afford, {UtilityColor("releasing the stored gold")}. Stored gold persists between stages.";

        public override string ItemLore => "When pigs fly, I'll be on the flight B741!";

        public override ItemTier Tier => ItemTier.Tier1;

        public override ItemTag[] ItemTags => new ItemTag[] { ItemTag.Utility, ItemTag.ExtractorUnitBlacklist, ItemTag.DevotionBlacklist, ItemTag.AIBlacklist, ItemTag.CannotShare, ItemTag.InteractableRelated, ItemTag.SacrificeBlacklist};

        public override GameObject ItemModel => LoadDropPrefab("PickupLifeSavings");

        public override Sprite ItemIcon => LoadItemIcon("texIconLifeSavings");

        public override ItemDisplayRuleDict CreateItemDisplayRules()
        {
            return null;
        }

        public override void Init()
        {
            base.Init();
            wadItemDef = CreateNewUntieredItem("PIGGYBANKWAD", null, isHidden: true);
            wadBuffDef = Content.CreateAndAddBuff("bdPiggyBankWad", Addressables.LoadAssetAsync<Sprite>("RoR2/Base/CritOnUse/texBuffFullCritIcon.tif").WaitForCompletion(), Color.green, true, false);
            ItemAPI.ApplyTagToItem(nameof(RainrotSharedUtils.SharedUtilsPlugin.PrinterProtection), ItemsDef);
        }

        public override void Hooks()
        {
            //On.RoR2.CharacterMaster.OnServerStageBegin += RegenerateRecord;
            On.RoR2.CostTypeDef.PayCost_PayCostContext_PayCostResults += LifeSavingsPayCost;
            On.EntityStates.Duplicator.Duplicating.DropDroplet += DuplicatorSpewChunks;
            On.EntityStates.Scrapper.ScrappingToIdle.OnEnter += ScrapperSpewChunks;
            On.RoR2.PurchaseInteraction.OnInteractionBegin += LifeSavingsInteraction;
        }
        public static void SpewChunks(Vector3 origin, int chunkCount, float goldValue)
        {
            GameObject moneyPackPrefab = Addressables.LoadAssetAsync<GameObject>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_Base_BonusGoldPackOnKill.BonusMoneyPack_prefab).WaitForCompletion();
            for (int m = 0; m < chunkCount; m++)
            {
                Vector3 randomPosition = new Vector3(UnityEngine.Random.Range(origin.x + 2f, origin.x - 2f), origin.y, UnityEngine.Random.Range(origin.z + 2f, origin.z));
                GameObject moneyPack = UnityEngine.Object.Instantiate<GameObject>(moneyPackPrefab, randomPosition, UnityEngine.Random.rotation);
                TeamFilter teamFilter = moneyPack.GetComponentInChildren<TeamFilter>();
                if (teamFilter)
                {
                    teamFilter.teamIndex = TeamIndex.Player;
                }
                MoneyPickup moneyPickup = moneyPack.GetComponentInChildren<MoneyPickup>();
                if (moneyPickup)
                {
                    moneyPickup.baseGoldReward = (int)(goldValue / (float)chunkCount);
                    moneyPickup.shouldScale = false;
                }
                NetworkServer.Spawn(moneyPack);
            }
        }

        private void LifeSavingsInteraction(On.RoR2.PurchaseInteraction.orig_OnInteractionBegin orig, PurchaseInteraction self, Interactor activator)
        {
            if(self.costType == CostTypeIndex.Money && self.cost > 0 && self.available)
            {
                if(self.CanBeAffordedByInteractor(activator) == false)
                {
                    if (activator.TryGetComponent(out LifeSavingsBehavior savings))
                    {
                        if (savings.body.HasBuff(LifeSavings.wadBuffDef))
                        {
                            SpewChunks(self.GetPosition(), savings.wadCount, savings.totalSavings);

                            EffectData effectData = new EffectData
                            {
                                origin = activator.transform.position,
                                genericFloat = 2f, //duration
                                genericUInt = Util.IntToUintPlusOne((int)this.ItemsDef.itemIndex)
                            };
                            effectData.SetNetworkedObjectReference(self.gameObject);
                            EffectManager.SpawnEffect(ItemTransferOrb.orbEffectPrefab, effectData, true);
                        }
                    }
                }
            }
            orig(self, activator);
        }

        private void ScrapperSpewChunks(On.EntityStates.Scrapper.ScrappingToIdle.orig_OnEnter orig, EntityStates.Scrapper.ScrappingToIdle self)
        {
            orig(self);
            if(self.gameObject.TryGetComponent(out GoldChunksOnPrint chunks))
            {
                chunks.SpewChunks(self.transform.position);
            }
        }

        private void DuplicatorSpewChunks(On.EntityStates.Duplicator.Duplicating.orig_DropDroplet orig, EntityStates.Duplicator.Duplicating self)
        {
            orig(self);
            if (self.gameObject.TryGetComponent(out GoldChunksOnPrint chunks))
            {
                Vector3 origin = self.transform.position;
                if (self.gameObject.TryGetComponent(out ShopTerminalBehavior terminal))
                    origin = terminal.dropTransform?.position ?? terminal.transform.position;
                chunks.SpewChunks(origin);
            }
        }

        private void LifeSavingsPayCost(On.RoR2.CostTypeDef.orig_PayCost_PayCostContext_PayCostResults orig, CostTypeDef self, CostTypeDef.PayCostContext context, CostTypeDef.PayCostResults result)
        {
            if (result.HasTakenItem(ItemsDef.itemIndex))
            {
                CharacterMasterNotificationQueue.CustomOverrideInfo overrideInfo = new CharacterMasterNotificationQueue.CustomOverrideInfo
                {
                    titleText = ItemName,
                    descriptionText = itemCostNotification
                };
                CharacterMasterNotificationQueue.SendCustomNotification(context.activatorMaster, ItemsDef.itemIndex, overrideInfo);

                if(context.activatorBody.TryGetComponent(out LifeSavingsBehavior savings))
                {
                    GoldChunksOnPrint chunks = null;
                    if (context.purchasedObject.TryGetComponent(out chunks) == false)
                    {
                        chunks = context.purchasedObject.AddComponent<GoldChunksOnPrint>();
                        chunks.chunkCount = context.activatorInventory.GetItemCountEffective(wadItemDef) + 1;
                    }
                    chunks.goldValue += savings.totalSavings;
                }
            }
            orig(self, context, result);
        }
    }
    public class LifeSavingsBehavior : BaseItemBodyBehavior
    {
        [ItemDefAssociation(useOnServer = true, useOnClient = false)]
        private static ItemDef GetItemDef() => LifeSavings.GetItem();

        int wadValue = 0;
        public int wadCount { get; private set; } = 0;
        private float savingsRate = 0f;
        private float savings;
        public float totalSavings => savings + body.inventory.GetItemCountPermanent(LifeSavings.wadItemDef) * wadValue;
        public void ClearSavings()
        {
            body.inventory.RemoveItemPermanent(LifeSavings.wadItemDef, wadCount);
            savings = 0;
            RecalculateSavingsRate();
        }
        void RecalculateSavingsRate()
        {
            wadCount = body.inventory.GetItemCountPermanent(LifeSavings.wadItemDef);
            body.SetBuffCount(LifeSavings.wadBuffDef.buffIndex, wadCount);
            savingsRate = ItemBase.GetStackValue(LifeSavings.savingsRateBase, LifeSavings.savingsRateStack, stack) * ( 1f / (1f + LifeSavings.savingsRateReductionPerWad * wadCount));
        }
        void OnEnable()
        {
            wadValue = CoinGun.CurrentBaseChestCost(LifeSavings.wadBaseValue);
            body.master.OnGoldCollected += AccrueSavings;
        }
        void OnDisable()
        {
            body.master.OnGoldCollected -= AccrueSavings;
        }

        private void AccrueSavings(float goldEarned)
        {
            savings += goldEarned * savingsRate;
            while(savings >= wadValue)
            {
                savings -= wadValue;
                body.inventory.GiveItemPermanent(LifeSavings.wadItemDef);
                RecalculateSavingsRate();
            }
        }

        private void FixedUpdate()
        {
            bool isBuffed = this.body.HasBuff(BottleCloud.cloudReadyBuff);
            bool isDebuffed = this.body.HasBuff(BottleCloud.cloudNotReadyBuff);
            bool isNeither = !isBuffed && !isDebuffed;
            if (isNeither)
            {
                this.body.AddBuff(BottleCloud.cloudReadyBuff);
            }
            bool isBoth = isBuffed && isDebuffed;
            if (isBoth)
            {
                this.body.RemoveBuff(BottleCloud.cloudReadyBuff);
            }
        }
    }
}
