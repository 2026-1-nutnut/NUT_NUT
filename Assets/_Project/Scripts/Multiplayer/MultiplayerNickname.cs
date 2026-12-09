using System;
using System.Globalization;
using UnityEngine;

namespace NutNut.Multiplayer
{
    public static class MultiplayerNickname
    {
        public const int MaxLength = 16;
        private const string PreferenceKey = "nutnut.multiplayer.nickname";
        private static string local;

        public static string Local
        {
            get
            {
                if (local != null) return local;
                local = Normalize(PlayerPrefs.GetString(PreferenceKey));
                if (local.Length == 0) SaveLocal("플레이어-" + Guid.NewGuid().ToString("N").Substring(0, 4));
                return local;
            }
        }

        public static void SaveLocal(string value)
        {
            string name = Normalize(value);
            if (name.Length == 0) throw new ArgumentException("사용할 수 없는 닉네임입니다.", nameof(value));
            if (name == local) return;
            PlayerPrefs.SetString(PreferenceKey, name);
            PlayerPrefs.Save();
            local = name;
        }

        public static string Normalize(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            string name = value.Trim();
            for (int i = 0; i < name.Length; i++)
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(name, i);
                if (category == UnicodeCategory.Control || category == UnicodeCategory.Format ||
                    category == UnicodeCategory.LineSeparator || category == UnicodeCategory.ParagraphSeparator ||
                    category == UnicodeCategory.Surrogate || name[i] == '<' || name[i] == '>')
                    return string.Empty;
                if (char.IsHighSurrogate(name[i])) i++;
            }
            name = name.Normalize();
            return name.Length <= MaxLength ? name : string.Empty;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => local = null;
    }
}
