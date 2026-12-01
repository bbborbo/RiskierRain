using SwanSongExtended.Items;
using RoR2;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using RoR2.Items;
using SwanSongExtended.Changes;

namespace SwanSongExtended.Components
{
    public class SuperScrapPaymentController : MonoBehaviour
    {
        public static float pollInterval = 0.1f;
        private float pollCountdown = 0.2f;
        public PurchaseInteraction purchaseInteraction;
        public int paymentCreditsRemaining;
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
            if (purchaseInteraction.available && activator != null)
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
                        paymentCreditsRemaining -= purchaseInteraction.cost;

                        if(triggerOnKills == true && GlobalEventManager.instance)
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
                            if(hc == null && this.TryGetComponent(out hc) == false)
                            {
                                hc = gameObject.AddComponent<HealthComponent>();
                                hc.health = 100;
                            }
                            DamageReport damageReport = new DamageReport(damageInfo, hc, damageInfo.damage, hc.fullCombinedHealth);
                            GlobalEventManager.instance.TriggerCharacterDeathProc(damageReport);
                        }
                    }
				}
            }

            if ((paymentCreditsRemaining < purchaseInteraction.cost && !ChimeraScrap.shouldSuperScrapOverBuy) 
                || paymentCreditsRemaining <= 0)
            {
                Destroy(this);
            }
        }
    }
}
