using R2API;
using RoR2;
using SwanSongExtended.Changes;
using SwanSongExtended.Components;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using static RainrotSharedUtils.SharedUtilsPlugin;
using static RainrotSharedUtils.Styling;

namespace SwanSongExtended.Items
{
    public class BrokenRecord : ItemBase<BrokenRecord>
    {
        public static ItemDef unbrokenItemDef;
        public static ItemDef usedItemDef;

        public static bool theSilliness = true;
        public static bool useUnbrokenItem = true;
        public static int creditsPermBase = 0;
        public static int creditsPermStack = 0;
        public static int creditsTempBase = 0;
        public static int creditsTempStack = 0;
        public static int creditsRentBase = 2;
        public static int creditsRentStack = 2;

        public static string brokenDesc => $"The first printer used on each stage prints {creditsRentBase} additional Ethereal copies. ";
        public static string brokenFullDesc => $"The first printer used on each stage prints {UtilityColor(creditsRentBase.ToString())} additional Ethereal copies {StackText($"+{creditsRentStack}")}. ";
        public static string brokenDescUsed = "At the start of each stage, it transforms into Broken Record.";
        public static string usedSuffix = " (Scratched)";

        public static string unbrokenNameSilly = "Unbroken Record";
        public static string unbrokenNameNotSilly = "Perfect Record";
        public static string unbrokenPickup = "I am untouchable!";
        public static string unbrokenDesc = "Breaks upon taking damage.";
        public override string ItemName => "Broken Record";

        public override string ItemLangTokenName => "BROKENRECORD";

        public override string ItemPickupDesc => brokenDesc + brokenDesc + brokenDesc.Substring(0, 9);

        public override string ItemFullDescription => brokenFullDesc + brokenFullDesc + brokenFullDesc + brokenFullDesc + brokenFullDesc + brokenFullDesc + brokenFullDesc + brokenFullDesc + brokenFullDesc;

        public override string ItemLore => "";

        public override ItemTier Tier => ItemTier.Tier2;

        public override ItemTag[] ItemTags => new ItemTag[] { ItemTag.InteractableRelated, ItemTag.Utility, ItemTag.Technology, ItemTag.AIBlacklist, ItemTag.OnStageBeginEffect, ItemTag.CannotDuplicate };

        public override GameObject ItemModel => LoadDropPrefab("PickupBrokenRecord");

        public override Sprite ItemIcon => LoadItemIcon("texIconBrokenRecord");
        public override bool CanBeTemporary => true;
        public override bool CanBeRental => false;

        public override ItemDisplayRuleDict CreateItemDisplayRules()
        {
            return null;
        }
        public override void Init()
        {
            base.Init();
            if (useUnbrokenItem)
            {
                unbrokenItemDef = CreateNewItem("PERFECTRECORD", 
                    LoadDropPrefab("PickupUnbrokenRecord"), LoadItemIcon("texIconUnbrokenRecord"),
                    Tier, ItemTags);

                DoLangForItem(unbrokenItemDef, theSilliness ? unbrokenNameSilly : unbrokenNameNotSilly, unbrokenPickup, unbrokenDesc);
                HG.ArrayUtils.ArrayAppend(ref ItemsDef.tags, ItemTag.WorldUnique);
            }
            if(theSilliness == false)
            {
                DoLangForItem(ItemsDef, ItemName, brokenDesc, brokenFullDesc, ItemLore);
            }
            usedItemDef = CreateNewUntieredItem("SCRATCHEDRECORD", LoadItemIcon("texIconBrokenRecordUsed"), canBeTemporary: CanBeTemporary, canBeRental: CanBeRental);
            DoLangForItem(usedItemDef, ItemName + usedSuffix, brokenDescUsed + brokenDescUsed + brokenDescUsed.Substring(0, 9), brokenDescUsed + brokenDescUsed + brokenDescUsed);

            ItemAPI.ApplyTagToItem(nameof(PrinterProtection), ItemsDef);
            //ItemAPI.ApplyTagToItem(nameof(PrinterProtection), unbrokenItemDef);
        }

        public override void Hooks()
        {
            if (useUnbrokenItem == true)
                GlobalEventManager.onServerDamageDealt += BreakUnbroken;
            On.RoR2.CostTypeDef.PayCost_PayCostContext_PayCostResults += BrokenRecordBrokenRecordBrokenRecord;
            On.RoR2.CharacterMaster.OnServerStageBegin += RegenerateRecord;
        }

        private void RegenerateRecord(On.RoR2.CharacterMaster.orig_OnServerStageBegin orig, CharacterMaster self, Stage stage)
        {
            orig(self, stage);
            if (NetworkServer.active && self.inventory)
            {
                int count = self.inventory.GetItemCountEffective(usedItemDef);
                if (count > 0)
                {
                    DoItemTransformation(self, usedItemDef, ItemsDef, count, CharacterMasterNotificationQueue.TransformationType.SaleStarRegen);
                }
            }
        }

        private void BrokenRecordBrokenRecordBrokenRecord(On.RoR2.CostTypeDef.orig_PayCost_PayCostContext_PayCostResults orig, CostTypeDef self, CostTypeDef.PayCostContext context, CostTypeDef.PayCostResults result)
        {
            orig(self, context, result);
            Inventory activatorInventory = context.activatorInventory;
            if (activatorInventory != null)
            {
                int count = activatorInventory.GetItemCountEffective(ItemsDef);
                if (count > 0 && ChimeraScrap.IsPrinter(self, context))
                {
                    SuperScrapPaymentController sspc = null;
                    if (context.purchasedObject.TryGetComponent(out sspc) == false)
                        sspc = context.purchasedObject.AddComponent<SuperScrapPaymentController>();


                    sspc.paymentCreditsPermanent = context.cost * GetStackValue(creditsPermBase, creditsPermStack, count);
                    sspc.paymentCreditsTemporary = context.cost * GetStackValue(creditsTempBase, creditsTempStack, count);
                    sspc.paymentCreditsEthereal = context.cost * GetStackValue(creditsRentBase, creditsRentStack, count);

                    DoItemTransformation(activatorInventory, ItemsDef, usedItemDef, count, CharacterMasterNotificationQueue.TransformationType.ConsumedItem);
                }
            }
        }

        private void BreakUnbroken(DamageReport damageReport)
        {
            int unbrokenCt = GetCountSpecific(damageReport.victimBody, unbrokenItemDef);
            if (unbrokenCt > 0)
            {
                DoItemTransformation(damageReport.victimBody, unbrokenItemDef, ItemsDef, unbrokenCt, CharacterMasterNotificationQueue.TransformationType.ConsumedItem);
            }
        }
    }
}
