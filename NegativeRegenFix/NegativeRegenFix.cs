using BepInEx;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using RoR2;
using System;
using UnityEngine;

namespace NegativeRegenFix
{
    [BepInPlugin(guid, modName, version)]
    public class NegativeRegenFix : BaseUnityPlugin
    {
        #region plugin info
        public static PluginInfo PInfo { get; private set; }
        public const string guid = "com." + teamName + "." + modName;
        public const string teamName = "HouseOfFruits";
        public const string modName = "NegativeRegenFix";
        public const string version = "1.0.0";
        #endregion

        public void Awake()
        {
            IL.RoR2.CharacterBody.RecalculateStats += RegenMultiplierFix;
        }
        private static void RegenMultiplierFix(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            int regenMultLocation = -1;
            int endRegenLocation = -1;

            //the final regen value is whatever gets assigned to the regen property
            bool b0 = c.TryGotoNext(MoveType.Before,
                x => x.MatchLdloc(out endRegenLocation),
                x => x.MatchCallOrCallvirt<CharacterBody>("set_regen")
                );
            if (b0 == false)
            {
                Debug.LogError("NegativeRegenFix hook failed: Breakpoint 0");
                return;
            }

            //go to regen section
            c.Index = 0;
            bool b1 = c.TryGotoNext(MoveType.After,
                x => x.MatchLdarg(0),
                x => x.MatchLdfld<CharacterBody>("baseRegen"),
                x => x.MatchLdarg(0),
                x => x.MatchLdfld<CharacterBody>("levelRegen")
                );
            if(b1 == false)
            {
                Debug.LogError("NegativeRegenFix hook failed: Breakpoint 1");
                return;
            }

            //the regen multiplier is the last local initialized to 1 before the final regen value is calculated
            bool b2 = c.TryGotoNext(MoveType.Before,
                x => x.MatchStloc(endRegenLocation)
                )
                && c.TryGotoPrev(MoveType.Before,
                x => x.MatchLdcR4(1),
                x => x.MatchStloc(out regenMultLocation)
                );
            if (b2 == false)
            {
                Debug.LogError("NegativeRegenFix hook failed: Breakpoint 2");
                return;
            }

            bool b3 = c.TryGotoNext(MoveType.After,
                /*x => x.MatchLdloc(regenMultLocation),
                x => x.MatchMul(),*/
                x => x.MatchStloc(endRegenLocation)
                );
            if (b3 == false)
            {
                Debug.LogError("NegativeRegenFix hook failed: Breakpoint 3");
                return;
            }

            c.Emit(OpCodes.Ldloc, endRegenLocation);
            c.Emit(OpCodes.Ldloc, regenMultLocation);
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<float, float, CharacterBody, float>>((currentRegen, regenMult, body) =>
            {
                if (body.HasBuff(JunkContent.Buffs.AffixEcho) || body.HasBuff(DLC1Content.Buffs.EliteEarth))
                    return 0;

                //calculate base regen/before items
                float bodyRegen = body.baseRegen + body.levelRegen * (body.level - 1);

                //subtract base regen from the calculated total to get the bonus regen
                float extraRegen = (currentRegen / regenMult) - bodyRegen;

                //end regen accomodating for negative regen using absolute value
                float endRegen = (bodyRegen + Mathf.Abs(bodyRegen) * (regenMult - 1)) + (extraRegen * regenMult);

                //for some stupid fucking reason the tonic regen buff is applied after all other stats so i have to accomodate for it separately and preemptively
                //thanks hopooo
                //a full x4 increase would turn negative regen into healing, so only cancel it out
                if (body.HasBuff(RoR2Content.Buffs.TonicBuff) && endRegen < 0)
                {
                    endRegen = 0;
                }

                return endRegen;
            });
            c.Emit(OpCodes.Stloc, endRegenLocation);
        }
    }
}
