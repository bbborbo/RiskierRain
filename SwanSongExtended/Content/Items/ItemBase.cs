using BepInEx.Configuration;
using R2API;
using RoR2;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using RoR2.ExpansionManagement;
using RoR2.EntitlementManagement;
using SwanSongExtended.Modules;
using HG;
using static RainrotSharedUtils.Extensions;

namespace SwanSongExtended.Items
{
    public abstract class ItemBase<T> : ItemBase where T : ItemBase<T>
    {
        public static T instance { get; private set; }
        public static bool IsLoaded()
        {
            return SharedBase.IsLoaded(instance);
        }
        public static ItemDef GetItem()
        {
            if (IsLoaded())
                return instance.ItemsDef;
            return null;
        }

        public ItemBase()
        {
            if (instance != null) throw new InvalidOperationException("Singleton class \"" + typeof(T).Name + "\" inheriting ItemBoilerplate/Item was instantiated twice");
            instance = this as T;
        }
    }

    public abstract class ItemBase : SharedBase
    {
        public override AssetBundle assetBundle => SwanSongPlugin.mainAssetBundle;
        public override string ConfigName => "Items : " + ItemName;


        public static Dictionary<string, ItemDef> DefDictionary = new Dictionary<string, ItemDef>();

        public abstract string ItemName { get; }
        public abstract string ItemLangTokenName { get; }
        public abstract string ItemPickupDesc { get; }
        public abstract string ItemFullDescription { get; }
        public abstract string ItemLore { get; }

        public abstract ItemTier Tier { get; }
        public abstract ItemTag[] ItemTags { get; }

        public abstract GameObject ItemModel { get; }
        public abstract Sprite ItemIcon { get; }
        public ItemDef ItemsDef;

        public virtual bool CanRemove { get; } = false;
        public virtual bool IsHidden { get; } = false;
        public virtual ExpansionDef RequiredExpansion { get; } = null;
        public virtual bool HalcyonShrineBias { get; } = false;
        public virtual bool CanBeTemporary { get; } = true;
        public virtual bool CanBeRental { get; } = true;

        public override void Init()
        {
            CreateItem();
            base.Init();
        }

        internal static bool CheckDLC1Entitlement()
        {
            EntitlementDef dlc1 = Addressables.LoadAssetAsync<EntitlementDef>("RoR2/DLC1/Common/entitlementDLC1.asset").WaitForCompletion();
            return CheckDLCEntitlement(dlc1);
        }

        internal static bool CheckDLCEntitlement(EntitlementDef expansion)
        {
            //LocalUser thisUser = PlayerCharacterMasterController.instances[0].networkUser.localUser;
            //LocalUserEntitlementTracker localEntitlement = EntitlementManager.localUserEntitlementTracker;
            //if (localEntitlement.UserHasEntitlement(thisUser, expansion))
            //{
            //    return true;
            //}
            if (EntitlementAbstractions.VerifyLocalSteamUser(expansion))
            {
                return true;
            }
            return false;
        }

        internal static void CloneVanillaDisplayRules(UnityEngine.Object newDef, UnityEngine.Object vanillaDef)
        {
            Debug.LogError("Unable to clone vanilla display rules!");
            return;
            if (newDef != null)
            {
                foreach (GameObject bodyPrefab in BodyCatalog.bodyPrefabs)
                {
                    CharacterModel model = bodyPrefab.GetComponentInChildren<CharacterModel>();
                    if (model)
                    {
                        ItemDisplayRuleSet idrs = model.itemDisplayRuleSet;
                        if (idrs)
                        {
                            // clone the original item display rule

                            Array.Resize(ref idrs.keyAssetRuleGroups, idrs.keyAssetRuleGroups.Length + 1);
                            idrs.keyAssetRuleGroups[idrs.keyAssetRuleGroups.Length - 1].displayRuleGroup = idrs.FindDisplayRuleGroup(vanillaDef);
                            idrs.keyAssetRuleGroups[idrs.keyAssetRuleGroups.Length - 1].keyAsset = newDef;

                            idrs.GenerateRuntimeValues();
                        }
                    }
                }
            }
        }

        public override void Lang()
        {
            DoLangForItem(ItemsDef, ItemName, ItemPickupDesc, ItemFullDescription, ItemLore);
            //LanguageAPI.Add("ITEM_" + ItemLangTokenName + "_NAME", ItemName);
            //LanguageAPI.Add("ITEM_" + ItemLangTokenName + "_PICKUP", ItemPickupDesc);
            //LanguageAPI.Add("ITEM_" + ItemLangTokenName + "_DESCRIPTION", ItemFullDescription);
            //LanguageAPI.Add("ITEM_" + ItemLangTokenName + "_LORE", ItemLore);
        }

        public abstract ItemDisplayRuleDict CreateItemDisplayRules();

        protected void CreateItem()
        {
            string tierNameString = Tier.ToString();
            if (!tierNameString.Contains("Tier"))
                tierNameString += "Tier";

            ItemsDef = CreateNewItem(ItemLangTokenName, ItemModel, ItemIcon, Tier, ItemTags, RequiredExpansion, IsHidden, CanBeTemporary, CanBeRental);

            var itemDisplayRules = CreateItemDisplayRules();
            if (itemDisplayRules == null)
            {
                itemDisplayRules = new ItemDisplayRuleDict();
            }

            //ItemAPI.Add(new CustomItem(ItemsDef, itemDisplayRules));
        }

        public static ItemDef CreateNewItem(string langTokenName, GameObject modelPrefab, Sprite iconSprite, ItemTier tier, 
            ItemTag[] itemTags = null, ExpansionDef requiredExpansion = null, bool isHidden = false, bool canBeTemporary = true, bool canBeRental = true)
        {
            ItemDef itemDef = CreateNewUntieredItem(langTokenName, iconSprite, tier, itemTags, isHidden, canBeTemporary, canBeRental);
            itemDef.pickupModelPrefab = modelPrefab;
            itemDef.requiredExpansion = requiredExpansion;
            return itemDef;
        }

        public static ItemDef CreateNewUntieredItem(string langTokenName, Sprite iconSprite, ItemTier tier = ItemTier.NoTier, 
            ItemTag[] itemTags = null, bool isHidden = false, bool canBeTemporary = false, bool canBeRental = false)
        {
            ItemDef itemDef = ScriptableObject.CreateInstance<ItemDef>();

            itemDef.name = "ITEM_" + langTokenName;
            itemDef.nameToken = "ITEM_" + langTokenName + "_NAME";
            itemDef.pickupToken = "ITEM_" + langTokenName + "_PICKUP";
            itemDef.descriptionToken = "ITEM_" + langTokenName + "_DESCRIPTION";
            itemDef.loreToken = "ITEM_" + langTokenName + "_LORE";
            itemDef.pickupIconSprite = iconSprite;
            itemDef.tier = tier;
            itemDef.deprecatedTier = tier;
            itemDef.hidden = isHidden;

            if(itemTags != null && itemTags.Length > 0)
            {
                itemDef.tags = itemTags;
                if (tier != ItemTier.Lunar)
                {
                    int i = itemDef.tags.Length;
                    if (canBeTemporary)
                    {
                        ArrayUtils.ArrayAppend(ref itemDef.tags, ref i, ItemTag.CanBeTemporary);
                    }
                    if (canBeRental)
                    {
                        ArrayUtils.ArrayAppend(ref itemDef.tags, ref i, ItemTag.CanBeRental);
                    }
                }
            }

            Content.AddItemDef(itemDef);
            return itemDef;
        }
        public void AddVoidItemRelationship(string itemToCorruptGuid)
        {
            AddVoidItemRelationship(itemToCorruptGuid, ItemsDef);
        }
        public static void AddVoidItemRelationship(string itemToCorruptGuid, ItemDef itemThatCorrupts)
        {
            SwanSongPlugin.LoadAsync<ItemDef>(itemToCorruptGuid, (itemToCorrupt) =>
            {
                Content.AddVoidItemRelationship(itemToCorrupt, itemThatCorrupts);
            });
        }
        public void AddVoidItemRelationship(ItemDef itemToCorrupt)
        {
            AddVoidItemRelationship(itemToCorrupt, ItemsDef);
        }
        public static void AddVoidItemRelationship(ItemDef itemToCorrupt, ItemDef itemThatCorrupts)
        {
            Content.AddVoidItemRelationship(itemToCorrupt, itemThatCorrupts);
        }
        public static void DoLangForItem(ItemDef itemDef, string name, string pickupDesc, string fullDesc = "", string lore = "")
        {
            LanguageAPI.Add(itemDef.nameToken, name);
            LanguageAPI.Add(itemDef.pickupToken, pickupDesc);
            LanguageAPI.Add(itemDef.descriptionToken, string.IsNullOrWhiteSpace(fullDesc) ? pickupDesc : fullDesc);
            LanguageAPI.Add(itemDef.loreToken, lore);
        }

        public static bool DoItemTransformation(CharacterMaster sender, ItemDef before, ItemDef after, int count, CharacterMasterNotificationQueue.TransformationType transformationType)
        {
            return DoItemTransformation(sender.inventory, before, after, count, transformationType);
        }
        public static bool DoItemTransformation(CharacterBody sender, ItemDef before, ItemDef after, int count, CharacterMasterNotificationQueue.TransformationType transformationType)
        {
            return DoItemTransformation(sender.inventory, before, after, count, transformationType);
        }
        public static bool DoItemTransformation(Inventory sender, ItemDef before, ItemDef after, int count, CharacterMasterNotificationQueue.TransformationType transformationType)
        {
            Inventory.ItemTransformation.TryTransformResult tryTransformResult;
            return new Inventory.ItemTransformation
            {
                originalItemIndex = before.itemIndex,
                newItemIndex = after.itemIndex,
                maxToTransform = count,
                transformationType = (ItemTransformationTypeIndex)transformationType
            }.TryTransform(sender, out tryTransformResult);
        }
        public int GetCount(CharacterBody body, bool permanentOnly = false)
        {
            if (body == null) 
                return 0;

            return GetCount(body.inventory, permanentOnly);
        }
        public int GetCount(Inventory inventory, bool permanentOnly = false)
        {
            if (inventory == null)
                return 0;

            if (permanentOnly)
                return inventory.GetItemCountPermanent(ItemsDef);
            return inventory.GetItemCountEffective(ItemsDef);
        }

        public int GetCount(CharacterMaster master, bool permanentOnly = false)
        {
            if (master == null) 
                return 0;

            return GetCount(master.inventory, permanentOnly);
        }

        public static int GetCountSpecific(CharacterBody body, ItemDef itemIndex)
        {
            if (!body || !body.inventory) { return 0; }

            return body.inventory.GetItemCountEffective(itemIndex);
        }

        public static float GetStackValue(float baseValue, float stackValue, int itemCount)
        {
            if (itemCount <= 0)
                return 0;
            return baseValue + stackValue * (itemCount - 1);
        }
        public static int GetStackValue(int baseValue, int stackValue, int itemCount)
        {
            if (itemCount <= 0)
                return 0;
            return baseValue + stackValue * (itemCount - 1);
        }

        public static GameObject LoadDropPrefab(string prefabName = "", AssetBundle bundle = null)
            => SwanSongPlugin.TryLoadFromBundle<GameObject>($"Assets/Models/DropPrefabs/Item/{prefabName}.prefab", bundle).FixItemModel();
        public static GameObject LoadDisplayPrefab(string prefabName = "", AssetBundle bundle = null)
            => SwanSongPlugin.TryLoadFromBundle<GameObject>($"Assets/Models/DisplayPrefabs/Item/{prefabName}.prefab", bundle) ?? Resources.Load<GameObject>("prefabs/NullModel");
        public static Sprite LoadItemIcon(string spriteName = "", AssetBundle bundle = null, bool fallBackOnWrench = false)
            => SwanSongPlugin.TryLoadSpriteFromBundle($"Assets/Textures/Icons/Item/{spriteName}.png", bundle, fallBackOnWrench);
    }
}