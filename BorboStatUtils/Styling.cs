using System;
using System.Collections.Generic;
using System.Text;

namespace RainrotSharedUtils
{
    public static class Styling
    {
        public static string AsPercent(this float d)
        {
            return (d * 100f).ToString() + "%";
        }
        public static string ConvertDecimal(float value) => AsPercent(value);
        public static string Italics(string text) => $"<i>{text}</i>";
        public static string DamageColor(string text) => $"<style=cIsDamage>{text}</style>";
        public static string HealingColor(string text) => $"<style=cIsHealing>{text}</style>";
        public static string DamageValueText(float value) => DamageColor(value.AsPercent() + " damage");
        public static string UtilityColor(string text) => $"<style=cIsUtility>{text}</style>";
        public static string RedText(string text) => HealthColor(text);
        public static string HealthColor(string text) => $"<style=cIsHealth>{text}</style>";
        public static string HexTierColor(string text) => $"<style=cDeath>{text}</style>";
        public static string KeywordText(string keyword, string sub) => $"<style=cKeywordName>{keyword}</style><style=cSub>{sub}</style>";
        public static string ScepterDescription(string desc) => $"\n<color=#d299ff>SCEPTER: {desc}</color>";
        public static string VoidColor(string text) => $"<style=cIsVoid>{text}</style>";
        public static string StackText(string text) => StackColor($"({text} per stack)");
        public static string StackColor(string text) => $"<style=cStack>{text}</style>";

        public static string GetAchievementNameToken(string identifier)
        {
            return $"ACHIEVEMENT_{identifier.ToUpperInvariant()}_NAME";
        }
        public static string GetAchievementDescriptionToken(string identifier)
        {
            return $"ACHIEVEMENT_{identifier.ToUpperInvariant()}_DESCRIPTION";
        }

        public static string NumToAdj(int num)
        {
            switch (num)
            {
                default:
                    return num + "th";
                case 1:
                    return num + "st";
                case 2:
                    return num + "nd";
                case 3:
                    return num + "rd";
            }
        }
    }
}
