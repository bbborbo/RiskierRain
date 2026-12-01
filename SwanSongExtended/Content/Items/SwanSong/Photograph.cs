using static R2API.RecalculateStatsAPI;
using static RainrotSharedUtils.Styling;
using BepInEx.Configuration;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using R2API;
using RoR2;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;
using RoR2.ExpansionManagement;
using SwanSongExtended.Modules;
using RoR2.Items;
using System.Linq;
using RoR2BepInExPack.GameAssetPathsBetter;
using RoR2BepInExPack.Utilities;
using static SwanSongExtended.Items.Photograph;
using static RainrotSharedUtils.MacroUtils.MacroUtilsModule;
using System.Reflection;
using MonoMod.RuntimeDetour;
using RainrotSharedUtils;

[assembly: HG.Reflection.SearchableAttribute.OptIn]

namespace SwanSongExtended.Items
{
    class Photograph : ItemBase<Photograph>
    {
        public static ItemTag DoNotPrint;
        public override bool CanBeRental => false;
        public static WeightedSelection<string> printerSpawncardPaths;
        public static bool includeDeploys = true;

        public static BuffDef photographCritBuff;
        public static float photographCritFreeBase = 0f;
        public static float photographCritFreeStack = 0f;
        public static float photographCritBase = 10f;
        public static float photographCritStack = 5f;
        public static int photographMaxPrintsBase = 3;
        public static int photographMaxPrintsStack = 0;
        public override string ItemName => "Photograph";

        public override string ItemLangTokenName => "PHOTOGRAPH";

        public override string ItemPickupDesc => "Printing items increases critical strike chance and damage. Resets at the start of each stage.";

        public override string ItemFullDescription => $"Spending items at any printer increases " +
            $"{DamageColor("critical strike chance")} and {DamageColor("critical strike damage")} " +
            $"by {DamageColor($"+{photographCritBase}%")} {StackText($"+{photographCritStack}%")}, " +
            $"up to {UtilityColor($"{photographMaxPrintsBase} times")} {StackText($"+{photographMaxPrintsStack}")}. " +
            $"Resets at the start of each stage.";

        public override string ItemLore => $"Did you get your photos printed?\n\n\"Bogos binted?\"\n\nHuh?\n\n\"Download GreenAlienHead\"";

        public override ItemTier Tier => ItemTier.Tier1;

        public override ItemTag[] ItemTags => new ItemTag[] { ItemTag.Damage, ItemTag.DevotionBlacklist, ItemTag.InteractableRelated, ItemTag.AIBlacklist };

        public override GameObject ItemModel => LoadDropPrefab("mdlPhotograph");

        public override Sprite ItemIcon => LoadItemIcon("texIconPhotograph");

        public override ItemDisplayRuleDict CreateItemDisplayRules()
        {
            return new ItemDisplayRuleDict();
        }

        public override void Init()
        {
            DoNotPrint = ItemAPI.AddItemTag(nameof(DoNotPrint));
            photographCritBuff = Content.CreateAndAddBuff(
                "bdPhotographCrit",
                Addressables.LoadAssetAsync<Sprite>("RoR2/Base/CritOnUse/texBuffFullCritIcon.tif").WaitForCompletion(),
                Color.magenta,
                true,
                false,
                BuffDef.StackingDisplayMethod.Percentage
                );
            printerSpawncardPaths = new WeightedSelection<string>();
            printerSpawncardPaths.AddChoice(RoR2_Base_Duplicator.iscDuplicator_asset, 8);
            printerSpawncardPaths.AddChoice(RoR2_Base_DuplicatorLarge.iscDuplicatorLarge_asset, 4);
            printerSpawncardPaths.AddChoice(RoR2_Base_DuplicatorMilitary.iscDuplicatorMilitary_asset, 2);
            base.Init();
            ItemAPI.ApplyTagToItem(nameof(DoNotPrint), ItemsDef);
        }

        public override void Hooks()
        {
            //On.RoR2.SceneDirector.PopulateScene += SceneDirector_PopulateScene;
            RoR2.Stage.onStageStartGlobal += PhotographPrinterSpawn;
            On.RoR2.Items.MultiShopCardUtils.OnNonMoneyPurchase += PhotographOnNonMoneyPurchase;
            //RoR2.SceneDirector.onPostPopulateSceneServer += PhotographForcedPrinter;
            GetStatCoefficients += PhotographCritBonus;
            ///RoR2.UI.LogBook.LogBookController+<>c.<>9__94_3
            //RoR2.CostTypeCatalog.<Init>g__PayCostItems|6_2
            var method = typeof(CostTypeCatalog)
                .GetMethod("<Init>g__PayCostItems|6_2", (BindingFlags)(-1));
            ILHook doNotThePhoto = new ILHook(method, DoNotThePhoto);
            On.RoR2.CostTypeCatalog.Init += CTCInit;
        }

        private void CTCInit(On.RoR2.CostTypeCatalog.orig_Init orig)
        {
            orig();
        }

        private static void DoNotThePhoto(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            int currentLoc = 9;
            bool b1 = 
                c.TryGotoNext(MoveType.Before, x => x.MatchLdfld<RoR2.CostTypeDef.PayCostContext>(nameof(RoR2.CostTypeDef.PayCostContext.avoidedItemIndex)))
                && c.TryGotoPrev(MoveType.After, x => x.MatchStloc(out currentLoc));
            if(b1 == false)
            {
                SharedUtilsPlugin.DebugBreakpoint(nameof(DoNotThePhoto));
                return;
            }
            c.Emit(OpCodes.Ldloc, currentLoc);
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<ItemIndex, CostTypeDef.PayCostContext, ItemIndex>>((currentIndex, context) =>
            {
                ///this could be optimized with a list of item indices that are DoNotPrint but....
                if (IsDoNotPrint(currentIndex) == false)
                    return currentIndex;
                if (DoesNotHaveEnoughNonRemovableItems(context.activatorInventory, context.cost, currentIndex))
                    return currentIndex;
                return context.avoidedItemIndex;

                bool DoesNotHaveEnoughNonRemovableItems(Inventory inv, int cost, ItemIndex itemIndexToIgnore = ItemIndex.None)
                {
                    int total = 0;
                    foreach(ItemIndex index in inv.itemAcquisitionOrder)
                    {
                        if (index == itemIndexToIgnore)
                            continue;
                        if (IsDoNotPrint(index))
                            continue;
                        if (inv._disabledItems.Contains(index))
                            continue;

                        total += inv.GetItemCountPermanent(index);
                        if (total >= cost)
                            return false;
                    }
                    return true;
                }

                bool IsDoNotPrint(ItemIndex item)
                {
                    return ItemCatalog.GetItemDef(item).ContainsTag(DoNotPrint);
                }
            });
            c.Emit(OpCodes.Stloc, currentLoc);
        }

        private void PhotographOnNonMoneyPurchase(On.RoR2.Items.MultiShopCardUtils.orig_OnNonMoneyPurchase orig, CostTypeDef.PayCostContext context)
        {
            orig(context);
            MasterMacroStats cpc = GetMacroStatsFromMaster(context.activatorMaster);
            if (cpc != null)
            {
                if (context.activatorBody && context.activatorBody.TryGetComponent(out BogosBinted bogos))
                {
                    bogos.RefreshCritBonus(cpc.printCountThisStage);
                }
            }
        }

        #region free printer
        private void PhotographForcedPrinter(SceneDirector self)
        {
            if (!Run.instance)
                return;

            SceneDef currentScene = Stage.instance.sceneDef;
            if (currentScene.preventStageAdvanceCounter
                || currentScene.sceneType == SceneType.Intermission
                || currentScene.sceneType == SceneType.Cutscene
                || currentScene.sceneType == SceneType.UntimedStage
                || currentScene.sceneType == SceneType.Junk)
                return;

            int itemCount = Util.GetItemCountForTeam(TeamIndex.Player, instance.ItemsDef.itemIndex, true, true);
            if (itemCount <= 0)
                return;

            Xoroshiro128Plus rng = Run.instance.stageRng;
            DirectorPlacementRule placementRule = new DirectorPlacementRule
            {
                placementMode =
                    SceneInfo.instance && SceneInfo.instance.approximateMapBoundMesh
                        ? DirectorPlacementRule.PlacementMode.RandomNormalized
                        : DirectorPlacementRule.PlacementMode.Random
            };

            string path = printerSpawncardPaths.Evaluate(rng.nextNormalizedFloat);
            Log.Debug("Photograph spawning printer: " + path);
            InteractableSpawnCard spawnCard = Addressables.LoadAssetAsync<InteractableSpawnCard>(path).WaitForCompletion();
            DirectorSpawnRequest spawnRequest = new DirectorSpawnRequest(spawnCard, placementRule, rng);

            GameObject pillarObject = DirectorCore.instance.TrySpawnObject(spawnRequest);
            //if (pillarObject)
            //{
            //    createdPillarObjects.Add(pillarObject);
            //    pillarTypeSpawnCount[pillarIndex]++;
            //}
        }

        private void SceneDirector_PopulateScene(On.RoR2.SceneDirector.orig_PopulateScene orig, SceneDirector self)
        {
            orig(self);

            if (!Run.instance)
                return;

            SceneDef currentScene = Stage.instance.sceneDef;
            if (currentScene.preventStageAdvanceCounter
                || currentScene.sceneType == SceneType.Intermission
                || currentScene.sceneType == SceneType.Cutscene
                || currentScene.sceneType == SceneType.UntimedStage
                || currentScene.sceneType == SceneType.Junk)
                return;

            int itemCount = Util.GetItemCountForTeam(TeamIndex.Player, instance.ItemsDef.itemIndex, true, true);
            if (itemCount <= 0)
                return;

            Xoroshiro128Plus rng = Run.instance.stageRng;
            DirectorPlacementRule placementRule = new DirectorPlacementRule
            {
                placementMode =
                    SceneInfo.instance && SceneInfo.instance.approximateMapBoundMesh
                        ? DirectorPlacementRule.PlacementMode.RandomNormalized
                        : DirectorPlacementRule.PlacementMode.Random
            };

            string path = printerSpawncardPaths.Evaluate(rng.nextNormalizedFloat);
            Log.Debug("Photograph spawning printer: " + path);
            InteractableSpawnCard spawnCard = Addressables.LoadAssetAsync<InteractableSpawnCard>(path).WaitForCompletion();
            DirectorSpawnRequest spawnRequest = new DirectorSpawnRequest(spawnCard, placementRule, rng);

            GameObject pillarObject = DirectorCore.instance.TrySpawnObject(spawnRequest);
            //if (pillarObject)
            //{
            //    createdPillarObjects.Add(pillarObject);
            //    pillarTypeSpawnCount[pillarIndex]++;
            //}
        }

        private void PhotographPrinterSpawn(Stage currentStage)
        {
            if (!Run.instance || !NetworkServer.active)
                return;

            SceneDef currentScene = currentStage.sceneDef;
            if (currentScene.sceneType == SceneType.Intermission
                || currentScene.sceneType == SceneType.Cutscene
                || currentScene.sceneType == SceneType.Junk)
                return;

            int itemCount = Util.GetItemCountForTeam(TeamIndex.Player, instance.ItemsDef.itemIndex, true, true);
            if (itemCount <= 0)
                return;

            Xoroshiro128Plus rng = Run.instance.stageRng;
            DirectorPlacementRule placementRule = new DirectorPlacementRule
            {
                placementMode = 
                    SceneInfo.instance && SceneInfo.instance.approximateMapBoundMesh 
                        ? DirectorPlacementRule.PlacementMode.RandomNormalized 
                        : DirectorPlacementRule.PlacementMode.Random
            };

            string path = printerSpawncardPaths.Evaluate(rng.nextNormalizedFloat);
            InteractableSpawnCard spawnCard = Addressables.LoadAssetAsync<InteractableSpawnCard>(path).WaitForCompletion();
            DirectorSpawnRequest spawnRequest = new DirectorSpawnRequest(spawnCard, placementRule, rng);

            GameObject pillarObject = DirectorCore.instance.TrySpawnObject(spawnRequest);
            Debug.Log($"(photograph) printer {pillarObject.name} spawned at " +
                $"[{pillarObject.transform.position.x}, {pillarObject.transform.position.y}, {pillarObject.transform.position.z}] ");
            //if (pillarObject)
            //{
            //    createdPillarObjects.Add(pillarObject);
            //    pillarTypeSpawnCount[pillarIndex]++;
            //}
        }
        #endregion

        private void PhotographCritBonus(CharacterBody sender, StatHookEventArgs args)
        {
            int itemCount = GetCount(sender);
            if (itemCount > 0)
            {
                args.critAdd += photographCritFreeBase + (photographCritFreeStack * (itemCount - 1));
                args.critDamageMultAdd += photographCritFreeBase + (photographCritFreeStack * (itemCount - 1));
            }
            int buffCount = sender.GetBuffCount(photographCritBuff);
            if (buffCount > 0)
            {
                args.critAdd += buffCount;
                args.critDamageMultAdd += buffCount * 0.01f;
            }
        }
    }
    public class BogosBinted : BaseItemBodyBehavior
    {
        [ItemDefAssociation(useOnServer = true, useOnClient = false)]
        private static ItemDef GetItemDef() => Photograph.GetItem();
        CharacterMaster master;
        bool isMinion = false;
        float refreshTimer = 0;
        const float refreshInterval = 10;
        void OnEnable()
        {
            master = body.master;
            if(Photograph.includeDeploys == true && body.isPlayerControlled == false && master.TryGetComponent(out Deployable deployable))
            {
                isMinion = true;
                master = deployable.ownerMaster;
            }
        }
        void OnDisable()
        {
            RefreshCritBonus();
        }

        int GetMaxPrints()
        {
            if (Photograph.photographMaxPrintsStack == 0)
                return Photograph.photographMaxPrintsBase;
            return (int)ItemBase.GetStackValue(Photograph.photographMaxPrintsBase, Photograph.photographMaxPrintsStack, stack);
        }
        public override void OnInventoryRefresh()
        {
            base.OnInventoryRefresh();
            if(stack == 0)
            {
                RefreshCritBonus();
                return;
            }
            GetPrintCountAndRefresh();
        }

        void FixedUpdate()
        {
            if (isMinion == false)
                return;
            if(refreshTimer > 0)
            {
                refreshTimer -= Time.fixedDeltaTime;
                return;
            }
            refreshTimer = refreshInterval;
            GetPrintCountAndRefresh();
        }

        public void GetPrintCountAndRefresh()
        {
            MasterMacroStats cpc = GetMacroStatsFromMaster(master);
            if (cpc != null)
            {
                int prints = cpc.printCountThisStage;
                RefreshCritBonus(prints);
            }
        }

        public void RefreshCritBonus(int prints = 0)
        {
            if (prints == 0)
            {
                body.SetBuffCount(Photograph.photographCritBuff.buffIndex, 0);
                return;
            }
            int count = (int)ItemBase.GetStackValue(Photograph.photographCritBase, Photograph.photographCritStack, stack);
            int maxPrints = (int)ItemBase.GetStackValue(photographMaxPrintsBase, photographMaxPrintsStack, stack);
            body.SetBuffCount(Photograph.photographCritBuff.buffIndex, count * Mathf.Min(maxPrints, prints));
        }
    }

}