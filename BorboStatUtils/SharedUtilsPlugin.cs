using BepInEx;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using R2API;
using R2API.Utils;
using RainrotSharedUtils.Frost;
using RainrotSharedUtils.Shelters;
using RainrotSharedUtils.Status;
using RoR2;
using RoR2.ContentManagement;
using RoR2.ExpansionManagement;
using System;
using System.Security;
using System.Security.Permissions;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using static RainrotSharedUtils.Styling;

#pragma warning disable CS0618 // Type or member is obsolete
[assembly: SecurityPermission(SecurityAction.RequestMinimum, SkipVerification = true)]
#pragma warning restore CS0618 // Type or member is obsolete
[module: UnverifiableCode]
#pragma warning disable 
namespace RainrotSharedUtils
{
    //[BepInDependency(MoreStats.MoreStatsPlugin.guid, BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency(R2API.LanguageAPI.PluginGUID, BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency(R2API.PrefabAPI.PluginGUID, BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency(R2API.ContentManagement.R2APIContentManager.PluginGUID, BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency(R2API.ItemAPI.PluginGUID, BepInDependency.DependencyFlags.HardDependency)]

    [BepInPlugin(guid, modName, version)]
    [R2APISubmoduleDependency(nameof(LanguageAPI))]
    public class SharedUtilsPlugin : BaseUnityPlugin
    {
        #region plugin info
        public static PluginInfo PInfo { get; private set; }
        public const string guid = "com." + teamName + "." + modName;
        public const string teamName = "RiskOfBrainrot";
        public const string modName = "RainrotSharedUtils";
        public const string version = "1.7.0";
        #endregion

        /// <summary>
        /// Apply this tag to an item to tell itemcost interactables to avoid consuming it
        /// </summary>
        public static ItemTag PrinterProtection;

        public const string noAttackSpeedKeywordName = "Exacting";
        public const string shelterKeywordToken = "2R4R_SHELTER_KEYWORD";
        public const string executeKeywordToken = "2R4R_EXECUTION_KEYWORD";
        /// <summary>
        /// Multiply the attack's total damage
        /// </summary>
        public const string noAttackSpeedMultiplicativeKeywordToken = "2R4R_NOATTACKSPEEDMULTIPLICATIVE_KEYWORD";
        /// <summary>
        /// Added to the attack's damage multiplier
        /// </summary>
        public const string noAttackSpeedAdditiveKeywordToken = "2R4R_NOATTACKSPEEDADDITIVE_KEYWORD";
        /// <summary>
        /// Simple form -- deprecated. Use Additive or Multiplicative versions instead.
        /// </summary>
        public const string noAttackSpeedKeywordToken = "2R4R_NOATTACKSPEED_KEYWORD";
        public const string sparkPickupKeywordToken = "2R4R_SPARKPICKUP_KEYWORD";
        public const string monoTriggerKeywordToken = "2R4R_MONOTRIGGER_KEYWORD";
        public const string dualTriggerKeywordToken = "2R4R_DUALTRIGGER_KEYWORD";
        public const float survivorExecuteThreshold = 0.15f;
        public static float GetSurvivorExecuteThreshold(bool isBoss)
        {
            if (isBoss)
                return survivorExecuteThreshold / 2;
            return survivorExecuteThreshold;
        }
        public static ExpansionDef dlc1 => Addressables.LoadAssetAsync<ExpansionDef>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC1_Common.DLC1_asset).WaitForCompletion();
        public static ExpansionDef dlc2 => Addressables.LoadAssetAsync<ExpansionDef>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC2_Common.DLC2_asset).WaitForCompletion();
        public static ExpansionDef dlc3 => Addressables.LoadAssetAsync<ExpansionDef>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC3.DLC3_asset).WaitForCompletion();
        public static ExpansionDef dlc4 => Addressables.LoadAssetAsync<ExpansionDef>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_DLC4.DLC4_asset).WaitForCompletion();

        public void Awake()
        {
            PrinterProtection = ItemAPI.AddItemTag(nameof(PrinterProtection));

            Assets.Init();
            ShelterUtilsModule.Init();
            FrostUtilsModule.Init();
            ShockUtilsModule.Init();
            MacroUtils.MacroUtilsModule.Init();
            Hooks.DoHooks();


            LanguageAPI.Add(executeKeywordToken,
                $"<style=cKeywordName>Finisher</style>" +
                $"<style=cSub>Enemies targeted by this skill can be " +
                $"<style=cIsHealth>instantly killed</style> if below " +
                $"<style=cIsHealth>{survivorExecuteThreshold * 100}% health</style>. " +
                $"{Italics("Effectiveness against Boss enemies is halved")}.</style>");


            LanguageAPI.Add(monoTriggerKeywordToken,
                $"<style=cKeywordName>Mono-Trigger</style>" +
                $"<style=cSub>Casting this ability consumes ALL available charges. Using more charges increases its power.</style>");
            LanguageAPI.Add(dualTriggerKeywordToken,
                $"<style=cKeywordName>Duplex Trigger</style>" +
                $"<style=cSub>Pressing this ability consumes HALF of its maximum charges. Using more charges increases its power. " +
                $"Releasing this ability consumes the other half of its maximum charges, but can be interrupted by other abilities.</style>");

            LanguageAPI.Add(executeKeywordToken,
                $"<style=cKeywordName>Finisher</style>" +
                $"<style=cSub>Enemies targeted by this skill can be " +
                $"<style=cIsHealth>instantly killed</style> if below " +
                $"<style=cIsHealth>{survivorExecuteThreshold * 100}% health</style>. " +
                $"{Italics("Effectiveness against Boss enemies is halved")}.</style>");

            LanguageAPI.Add(noAttackSpeedKeywordToken,
                FormatExacting("", "<style=cIsDamage>increase</style> this attack's <style=cIsDamage>total damage</style>."
                ));
            LanguageAPI.Add(noAttackSpeedMultiplicativeKeywordToken,
                FormatExacting("Multiplicative", "<style=cIsDamage>multiply</style> this attack's <style=cIsDamage>total damage</style>."
                ));
            LanguageAPI.Add(noAttackSpeedAdditiveKeywordToken,
                FormatExacting("Additive", "are <style=cIsDamage>added to</style> this attack's <style=cIsDamage>damage multiplier</style>."
                ));

            string FormatExacting(string exactingType, string attackSpeedBonusesThen)
            {
                string keywordName = 
                    string.IsNullOrWhiteSpace(exactingType) ? noAttackSpeedKeywordName 
                    : $"{noAttackSpeedKeywordName} ({exactingType})";
                return $"<style=cKeywordName>{keywordName}</style>" +
                $"<style=cSub>This skill will always take the same amount of time to cast, " +
                $"and is <style=cIsHealth>unaffected by attack speed bonuses</style>. " +
                $"Instead, attack speed bonuses {attackSpeedBonusesThen}.</style>";
            }

            LanguageAPI.Add(shelterKeywordToken,
                $"<style=cKeywordName>Shelter</style>" +
                $"<style=cSub>Protects from storms and fog.</style>");

            LanguageAPI.Add(sparkPickupKeywordToken,
                $"<style=cKeywordName>Energizing Sparks</style>" +
                $"<style=cSub>Creates <style=cIsDamage>spark pickups</style> that increase the " +
                $"<style=cIsDamage>attack speed</style> of all allies within <style=cIsDamage>{Assets.nebulaBoosterBuffRadius}m</style> " +
                $"by <style=cIsDamage>{Assets.sparkBoosterAspdBonus * 100}%</style> for {Assets.nebulaBoosterBuffDuration} seconds. " +
                $"Can stack up to {Assets.maxNebulaBoosterStackCount} times.</style>");
        }

        public static void DebugBreakpoint(string methodName, int breakpointNumber = -1)
        {
            string s = $"{modName}: {methodName} IL hook failed!";
            if (breakpointNumber >= 0)
                s += $" (breakpoint {breakpointNumber})";
            Debug.LogError(s);
        }

        public static AssetReferenceT<T> LoadAsync<T>(string guid, Action<T> callback) where T : UnityEngine.Object
        {
            void onCompleted(AsyncOperationHandle<T> handle)
            {
                if (!(handle.Result is T) || handle.Status != UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationStatus.Succeeded)
                {
                    Debug.LogError($"Failed to load asset [{handle.DebugName}] : {handle.OperationException}");
                    return;
                }

                callback(handle.Result);
            }

            AssetReferenceT<T> ref1 = new AssetReferenceT<T>(guid);
            AsyncOperationHandle<T> handle = AssetAsyncReferenceManager<T>.LoadAsset(ref1);

            if (callback == null)
            {
                return ref1;
            }

            if (handle.IsDone)
            {
                onCompleted(handle);
                return ref1;
            }

            handle.Completed += onCompleted;
            return ref1;
        }

        //public void FixedUpdate()
        //{
        //    FrostUtilsModule.FixedUpdate();
        //}
    }
}
