using SwanSongExtended.Items;
using RoR2;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using RoR2.Items;
using SwanSongExtended.Changes;
using static SwanSongExtended.Modules.Hooks; //some of the payment controller logic is handled here

namespace SwanSongExtended.Components
{
    public class SuperScrapPaymentController : MonoBehaviour
    {
        public static float pollInterval = 0.1f;
        private float pollCountdown = 0.2f;
        public PurchaseInteraction purchaseInteraction;
        public int paymentCreditsPermanent;
        public int paymentCreditsTemporary;
        public int paymentCreditsEthereal;
        public ItemStorageType itemType;
        public int paymentCreditsTotal => paymentCreditsPermanent + paymentCreditsTemporary + paymentCreditsEthereal;
        public bool triggerOnKills = false;
        private HealthComponent hc;
        public void Start()
        {
            purchaseInteraction = GetComponent<PurchaseInteraction>();
            if(purchaseInteraction == null)
            {
                Debug.LogError("No PurchaseInteraction on SuperScrapPaymentController. Aborting!");
                Destroy(this);
            }
        }
        public void FixedUpdate()
        {
            if (!NetworkServer.active)
                return;

            pollCountdown -= Time.fixedDeltaTime;
            if (pollCountdown > 0)
                return;
            pollCountdown += pollInterval;

            Interactor activator = purchaseInteraction.lastActivator;
            if (purchaseInteraction.available == false || activator == null)
                return;
            if(paymentCreditsTotal >= purchaseInteraction.cost || (ChimeraScrap.shouldSuperScrapOverBuy && paymentCreditsTotal > 0))
            {
                if (TryPay(activator))
                    return;
            }

            if ((paymentCreditsTotal < purchaseInteraction.cost && !ChimeraScrap.shouldSuperScrapOverBuy) 
                || paymentCreditsTotal <= 0)
            {
                Destroy(this);
            }
        }

        private bool TryPay(Interactor activator)
        {
            CostTypeDef.PayCostContext payCostContext;
            using (CostTypeDef.PayCostContext.pool.Request(out payCostContext))
            {
                CharacterBody body = activator.GetComponent<CharacterBody>();
                CostTypeDef costTypeDef = CostTypeCatalog.GetCostTypeDef(purchaseInteraction.costType);

                payCostContext.activator = activator;
                payCostContext.activatorBody = body;
                payCostContext.activatorMaster = (body ? body.master : null);
                payCostContext.activatorInventory = (body ? body.inventory : null);
                payCostContext.purchasedObject = base.gameObject;
                payCostContext.purchaseInteraction = purchaseInteraction;
                payCostContext.costTypeDef = costTypeDef;
                payCostContext.cost = purchaseInteraction.cost;
                payCostContext.rng = purchaseInteraction.rng;
                CostTypeDef.PayCostResults payCostResults;
                using (CostTypeDef.PayCostResults.pool.Request(out payCostResults))
                {
                    MultiShopCardUtils.OnNonMoneyPurchase(payCostContext);
                    //costTypeDef.PayCost(payCostContext, payCostResults);
                    purchaseInteraction.onPurchase.Invoke(activator);
                    purchaseInteraction.onDetailedPurchaseServer.Invoke(payCostContext, payCostResults);
                    int cost = purchaseInteraction.cost;
                    int costToRemove = 0;
                    this.itemType = ItemStorageType.None;
                    AllocateCost(ref paymentCreditsPermanent, ItemStorageType.Permanent);
                    AllocateCost(ref paymentCreditsTemporary, ItemStorageType.Temporary);
                    AllocateCost(ref paymentCreditsEthereal, ItemStorageType.Rental);
                    void AllocateCost(ref int creditPool, ItemStorageType storageType)
                    {
                        if (creditPool <= 0 || cost <= 0)
                            return;
                        //if creditPool is 5 and cost is 1, remainingCost will be 4
                        costToRemove = Mathf.Min(cost, creditPool);
                        creditPool -= costToRemove;
                        cost -= costToRemove;
                        if (this.itemType == ItemStorageType.None)
                            this.itemType = storageType;
                    }

                    if (triggerOnKills == true && GlobalEventManager.instance)
                    {
                        DamageInfo damageInfo = new DamageInfo
                        {
                            attacker = activator.gameObject,
                            crit = body.RollCrit(),
                            damage = body.damage,
                            position = base.transform.position,
                            procCoefficient = 1.0f,
                            damageType = DamageTypeCombo.Generic,
                            damageColorIndex = DamageColorIndex.WeakPoint
                        };
                        if (hc == null && this.TryGetComponent(out hc) == false)
                        {
                            hc = gameObject.AddComponent<HealthComponent>();
                            hc.health = 100;
                        }
                        DamageReport damageReport = new DamageReport(damageInfo, hc, damageInfo.damage, hc.fullCombinedHealth);
                        GlobalEventManager.instance.TriggerCharacterDeathProc(damageReport);
                    }
                }
            }
            return true;
        }
    }
}
