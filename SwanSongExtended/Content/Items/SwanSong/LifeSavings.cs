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

        public override string ItemFullDescription => $"Gain {UtilityColor(savingsRateBase.AsPercent())} {StackText($"+{savingsRateStack.AsPercent()}")} extra gold, {UtilityColor("stored in savings")}. Turns into {UtilityColor("scrap")} when attempting to purchase an interactable you cannot afford, {UtilityColor("releasing the stored gold")}. Stored gold persists between stages.";

        public override string ItemLore => "";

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
            wadItemDef = CreateNewUntieredItem("PIGGYBANKWAD", null, isHidden: hideWad);
            Sprite s = Addressables.LoadAssetAsync<Sprite>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_Base_CritOnUse.texBuffFullCritIcon_tif_texBuffFullCritIcon_).WaitForCompletion();
            wadBuffDef = Content.CreateAndAddBuff("bdPiggyBankWad", s, Color.green, true, false);
            ItemAPI.ApplyTagToItem(nameof(RainrotSharedUtils.SharedUtilsPlugin.PrinterProtection), ItemsDef);
        }

        public override void Hooks()
        {
            //On.RoR2.CharacterMaster.OnServerStageBegin += RegenerateRecord;
            On.RoR2.CostTypeDef.PayCost_PayCostContext_PayCostResults += LifeSavingsPayCost;
            On.EntityStates.Duplicator.Duplicating.DropDroplet += DuplicatorSpewChunks;
            On.EntityStates.Scrapper.ScrappingToIdle.OnEnter += ScrapperSpewChunks;
            On.RoR2.PurchaseInteraction.OnInteractionBegin += LifeSavingsInteraction;
            On.RoR2.PurchaseInteraction.GetInteractability += LifeSavingsInteractability;
            On.RoR2.PurchaseInteraction.CanBeAffordedByInteractor += LifeSavingsAffordability;
            On.RoR2.ScrapperController.BeginScrapping_UniquePickup += LifeSavingsPayScrapper;
        }

        private void LifeSavingsPayScrapper(On.RoR2.ScrapperController.orig_BeginScrapping_UniquePickup orig, ScrapperController self, UniquePickup pickupToTake)
        {
            if (NetworkServer.active == true)
            {
                PickupDef pickup = PickupCatalog.GetPickupDef(pickupToTake.pickupIndex);
                if(pickup != null)
                {
                    if(self.interactor.TryGetComponent(out CharacterBody activatorBody))
                        if(ItemCatalog.GetItemDef((pickup != null) ? pickup.itemIndex : ItemIndex.None) == ItemsDef)
                            BreakSavingsAtPrinter(activatorBody, self.gameObject);
                }
            }

            orig(self, pickupToTake);
        }

        private bool LifeSavingsAffordability(On.RoR2.PurchaseInteraction.orig_CanBeAffordedByInteractor orig, PurchaseInteraction self, Interactor activator)
        {
            bool b = orig(self, activator);
            return b;
        }

        private Interactability LifeSavingsInteractability(On.RoR2.PurchaseInteraction.orig_GetInteractability orig, PurchaseInteraction self, Interactor activator)
        {
            Interactability interactability = orig(self, activator);
            if(interactability == Interactability.ConditionsNotMet && self.costType == CostTypeIndex.Money && self.cost > 0)
            {
                if (activator.TryGetComponent(out LifeSavingsBehavior savings))
                {
                    return Interactability.Available;
                }
            }
            return interactability;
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
                            DoItemTransformation(savings.body, ItemsDef, RoR2Content.Items.ScrapWhite, savings.stack, CharacterMasterNotificationQueue.TransformationType.ConsumedItem);
                            float delay = 1f;
                            //SpewChunks(self.GetPosition(), savings.wadCount, savings.totalSavings);
                            GoldChunksOnPrint chunks = null;
                            if (self.TryGetComponent(out chunks) == false)
                            {
                                chunks = self.gameObject.AddComponent<GoldChunksOnPrint>();
                                chunks.chunkCount = savings.body.inventory.GetItemCountEffective(wadItemDef) + 1;
                            }
                            chunks.goldValue += savings.totalSavings;
                            chunks.spewDelay = delay;
                            savings.ClearSavings();

                            EffectData effectData = new EffectData
                            {
                                origin = activator.transform.position,
                                genericFloat = delay, //duration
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
                Debug.Log("Scrapper spew");
                chunks.SpewChunks(self.transform.position);
            }
        }

        private void DuplicatorSpewChunks(On.EntityStates.Duplicator.Duplicating.orig_DropDroplet orig, EntityStates.Duplicator.Duplicating self)
        {
            orig(self);
            if (self.gameObject.TryGetComponent(out GoldChunksOnPrint chunks))
            {
                Debug.Log("Printer spew");
                Vector3 origin = self.transform.position;
                if (self.gameObject.TryGetComponent(out ShopTerminalBehavior terminal))
                    origin = terminal.dropTransform?.position ?? terminal.transform.position;
                chunks.SpewChunks(origin);
            }
        }

        private void LifeSavingsPayCost(On.RoR2.CostTypeDef.orig_PayCost_PayCostContext_PayCostResults orig, CostTypeDef self, CostTypeDef.PayCostContext context, CostTypeDef.PayCostResults result)
        {
            orig(self, context, result);
            if (result.HasTakenItem(ItemsDef.itemIndex))
            {
                Debug.Log("sdfjhbsjdsbhjcjbhdhbj");
                BreakSavingsAtPrinter(context.activatorBody, context.purchasedObject);
            }
        }

        private void BreakSavingsAtPrinter(CharacterBody body, GameObject purchasedObject)
        {
            CharacterMasterNotificationQueue.CustomOverrideInfo overrideInfo = new CharacterMasterNotificationQueue.CustomOverrideInfo
            {
                titleText = ItemName,
                descriptionText = itemCostNotification
            };
            CharacterMasterNotificationQueue.SendCustomNotification(body.master, ItemsDef.itemIndex, overrideInfo);

            if (body.TryGetComponent(out LifeSavingsBehavior savings))
            {
                GoldChunksOnPrint chunks = null;
                if (purchasedObject.TryGetComponent(out chunks) == false)
                {
                    chunks = purchasedObject.AddComponent<GoldChunksOnPrint>();
                    chunks.chunkCount = body.inventory.GetItemCountEffective(wadItemDef) + 1;
                }
                chunks.goldValue += savings.totalSavings;
                savings.ClearSavings();
            }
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
            savings = 0;
            body.inventory.RemoveItemPermanent(LifeSavings.wadItemDef, body.inventory.GetItemCountPermanent(LifeSavings.wadItemDef));
            RecalculateSavingsRate();
        }
        void RecalculateSavingsRate()
        {
            wadCount = body.inventory.GetItemCountPermanent(LifeSavings.wadItemDef);
            body.SetBuffCount(LifeSavings.wadBuffDef.buffIndex, wadCount);

            float baseSavingsRate = LifeSavings.savingsRateBase + LifeSavings.savingsRateStack * (stack - 1);//ItemBase.GetStackValue(LifeSavings.savingsRateBase, LifeSavings.savingsRateStack, stack)
            savingsRate = baseSavingsRate * (1f / (1f + LifeSavings.savingsRateReductionPerWad * wadCount));
        }
        void OnEnable()
        {
            savings = 0;
            wadValue = CoinGun.CurrentBaseChestCost(LifeSavings.wadBaseValue);
            RecalculateSavingsRate();
            body.master.OnGoldCollected += AccrueSavings;
        }
        void OnDisable()
        {
            body.SetBuffCount(LifeSavings.wadBuffDef.buffIndex, 0);
            body.master.OnGoldCollected -= AccrueSavings;
        }

        public override void OnInventoryRefresh()
        {
            base.OnInventoryRefresh();
            RecalculateSavingsRate();
        }

        private void AccrueSavings(float goldEarned)
        {
            savings += goldEarned * savingsRate;
            Debug.Log(savings);
            while (savings >= wadValue)
            {
                savings -= wadValue;
                body.inventory.GiveItemPermanent(LifeSavings.wadItemDef);
                RecalculateSavingsRate();
            }
        }
    }
}
