using RoR2;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using static MoreStats.OnHit;
using SwanSongExtended.Items;
using SwanSongExtended.Components;
using UnityEngine.Networking;
using RoR2BepInExPack.GameAssetPathsBetter;
using UnityEngine.AddressableAssets;

namespace SwanSongExtended.Modules
{
    public static class Hooks
    {
        private static WeightedSelection<string> printerSpawncardPaths;
        public static void Init()
        {
            printerSpawncardPaths = new WeightedSelection<string>();
            printerSpawncardPaths.AddChoice(RoR2_Base_Duplicator.iscDuplicator_asset, 8);
            printerSpawncardPaths.AddChoice(RoR2_Base_DuplicatorLarge.iscDuplicatorLarge_asset, 5);
            printerSpawncardPaths.AddChoice(RoR2_Base_DuplicatorMilitary.iscDuplicatorMilitary_asset, 2);
            printerSpawncardPaths.AddChoice(RoR2_Base_DuplicatorWild.iscDuplicatorWild_asset, 1);

            On.RoR2.ShopTerminalBehavior.DropPickup_bool += DuplicatorPickupType;
            On.RoR2.GlobalEventManager.OnCharacterDeath += SquidOnDeath;
            RoR2.Stage.onStageStartGlobal += PhotographPrinterSpawn;

            //On.RoR2.CharacterBody.OnSkillActivated += SnailyOnSkill;
        }
        private static void PhotographPrinterSpawn(Stage currentStage)
        {
            if (!Run.instance || !NetworkServer.active)
                return;

            SceneDef currentScene = currentStage.sceneDef;
            if (currentScene.sceneType == SceneType.Intermission
                || currentScene.sceneType == SceneType.Cutscene
                || currentScene.sceneType == SceneType.Junk)
                return;

            int itemCount = 0;

            ItemDef photo = Photograph.GetItem();
            if (photo != null)
                itemCount += Util.GetItemCountForTeam(TeamIndex.Player, photo.itemIndex, true, true);

            //ItemDef record = BrokenRecord.GetItem();
            //if (record != null)
            //    itemCount += Util.GetItemCountForTeam(TeamIndex.Player, record.itemIndex, true, true);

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

        private static void DuplicatorPickupType(On.RoR2.ShopTerminalBehavior.orig_DropPickup_bool orig, ShopTerminalBehavior self, bool isDuplicated)
        {
            ItemStorageType cached = self.storageType;

            SuperScrapPaymentController superScrap = null;
            if (self.TryGetComponent(out superScrap))
            {
                if(superScrap.itemType == ItemStorageType.Permanent || superScrap.itemType == ItemStorageType.Temporary || superScrap.itemType == ItemStorageType.Rental)
                {
                    self.storageType = superScrap.itemType;
                    superScrap.itemType = ItemStorageType.Permanent;
                }
            }

            orig(self, isDuplicated);

            if (superScrap != null)
            {
                self.storageType = cached;
            }
        }

        //private static void SnailyOnSkill(On.RoR2.CharacterBody.orig_OnSkillActivated orig, CharacterBody self, GenericSkill skill)
        //{
        //    orig(self, skill);
        //
        //    if (skill != self.skillLocator.primary)
        //        return;
        //    int count = 0;
        //    if(RainbowWave.instance != null && RainbowWave.instance.isEnabled && self.HasBuff(RainbowWave.rainbowBuff))
        //    {
        //        count = RainbowWave.instance.GetCount(self);
        //        RainbowWave.FireRainbowWave(self, count - 1);
        //    }
        //    else if(Boomerang.instance != null && Boomerang.instance.isEnabled && self.HasBuff(Boomerang.boomerangBuff))
        //    {
        //        count = Boomerang.instance.GetCount(self);
        //        Boomerang.FireBoomerang(self, count - 1);
        //    }
        //    else if(Peashooter.instance != null && Peashooter.instance.isEnabled && (count = Peashooter.instance.GetCount(self)) > 0)
        //    {
        //        Peashooter.FirePeashooter(self, count - 1);
        //    }
        //}

        #region squid hooks

        private static void SquidOnDeath(On.RoR2.GlobalEventManager.orig_OnCharacterDeath orig, GlobalEventManager self, DamageReport damageReport)
        {
            orig(self, damageReport);
            int squidCount = CountSquids(damageReport.victimBody);
            if (squidCount == 0) { return; }
            SquidDeathBlast(damageReport.victimBody, squidCount);
        }

        private static void SquidDeathBlast(CharacterBody body, int squidCount)
        {
            //temp location. put somewhere good later! when you do that you can also 
            float radiusBase = 28f;
            //float durationBase = 12f;
            //EffectManager.SpawnEffect(scugNovaEffectPrefab, new EffectData
            //{
            //    origin = body.transform.position,
            //    scale = radiusBase
            //}, true);
            //ChillRework.ChillRework.ApplyChillSphere(body.corePosition, radiusBase, body.teamComponent.teamIndex, durationBase);
            BlastAttack squidNova = new BlastAttack()
            {
                baseDamage = (4f + 1f * (squidCount -1)) * body.damage, //400% to trigger those effects? i think???
                radius = radiusBase,
                procCoefficient = 1f,
                position = body.transform.position,
                attacker = body.gameObject,
                baseForce = 900,
                crit = Util.CheckRoll(body.crit, body.master),
                falloffModel = BlastAttack.FalloffModel.None,
                damageType = DamageType.ClayGoo,
                teamIndex = TeamComponent.GetObjectTeam(body.gameObject)
            };
            squidNova.Fire();
        }

        private static int CountSquids(CharacterBody body)
        {
            if (!body) { return 0; }
            TeamIndex team = body.teamComponent.teamIndex;
            int num = 0;//number of squid items on at least one time. idk man helpp
            using (IEnumerator<CharacterMaster> enumerator = CharacterMaster.readOnlyInstancesList.GetEnumerator())//gets each character on the (a?) team and checks each ones inventory
            {
                while (enumerator.MoveNext())
                {
                    int itemCount = enumerator.Current.inventory.GetItemCountEffective(RoR2Content.Items.Squid);
                    if (itemCount > 0 && enumerator.Current.teamIndex == team)
                    {
                        num += itemCount;
                    }
                }
            }
            return num;
        }
        #endregion
    }

}
