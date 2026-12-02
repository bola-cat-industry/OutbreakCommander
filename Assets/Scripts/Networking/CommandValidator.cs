using System;
using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Core;

namespace OutbreakCommander.Networking
{
    /// <summary>
    /// Validates commands that remote clients send to the host before they reach the simulation.
    /// The host is authoritative, but a modified client can send any bytes, so every field is checked here:
    /// known command type, bounded target list, finite positions inside the map, and a per-client rate limit.
    /// Semantic checks (ownership, unit types, costs) stay in MatchSimulation.
    /// </summary>
    public static class CommandValidator
    {
        /// <summary>More than any real selection needs; keeps a single command cheap to process.</summary>
        public const int MaxTargetIds = 1024;

        /// <summary>Map is 1000 m; leave room for positions slightly outside the playable area.</summary>
        private const float MaxHorizontal = 600f;
        private const float MinHeight = -50f;
        private const float MaxHeight = 300f;

        /// <summary>Token bucket: sustained commands per second and burst size per client.</summary>
        private const float RatePerSecond = 40f;
        private const float Burst = 120f;

        private struct Bucket
        {
            public float Tokens;
            public float LastTime;
        }

        private static readonly Dictionary<ulong, Bucket> Buckets = new Dictionary<ulong, Bucket>();

        public static bool TryValidate(byte cmdType, int[] targetIds, ref Vector3 worldPos, ref Vector3 formationRight, out string reason)
        {
            reason = null;
            if (!Enum.IsDefined(typeof(CommandType), (int)cmdType)) { reason = "unknown command type"; return false; }
            if (targetIds != null && targetIds.Length > MaxTargetIds) { reason = "too many targets"; return false; }
            if (!IsFinite(worldPos) || !IsFinite(formationRight)) { reason = "non-finite vector"; return false; }

            // ShareResources carries mass/energy amounts in WorldPosition, not a map position;
            // ExecuteShareResources clamps those against the sender's storage itself.
            if ((CommandType)cmdType != CommandType.ShareResources) worldPos = ClampToMap(worldPos);
            formationRight = Vector3.ClampMagnitude(formationRight, 2f * MaxHorizontal);
            return true;
        }

        /// <summary>True if the client may send another command now; consumes one token.</summary>
        public static bool AllowCommand(ulong clientId, float now)
        {
            if (!Buckets.TryGetValue(clientId, out var b)) b = new Bucket { Tokens = Burst, LastTime = now };
            b.Tokens = Mathf.Min(Burst, b.Tokens + (now - b.LastTime) * RatePerSecond);
            b.LastTime = now;
            bool ok = b.Tokens >= 1f;
            if (ok) b.Tokens -= 1f;
            Buckets[clientId] = b;
            return ok;
        }

        public static void Forget(ulong clientId) => Buckets.Remove(clientId);

        /// <summary>UTF-8 capacity of FixedString32Bytes; a longer string makes its constructor throw.</summary>
        public const int MaxNameBytes = 29;

        /// <summary>
        /// Removes rich-text tags and control characters from a player name and limits its length,
        /// both in characters and in UTF-8 bytes so it always fits into a FixedString32Bytes.
        /// </summary>
        public static string SanitizeName(string raw, int maxLength = 24)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            var chars = new System.Text.StringBuilder(raw.Length);
            foreach (char c in raw)
            {
                if (char.IsControl(c) || c == '<' || c == '>') continue;
                chars.Append(c);
            }
            string s = chars.ToString().Trim();

            // Cut by characters and bytes without splitting a surrogate pair (emoji).
            int chars16 = 0, bytes = 0;
            while (chars16 < s.Length)
            {
                int step = char.IsSurrogatePair(s, chars16) ? 2 : 1;
                int size = System.Text.Encoding.UTF8.GetByteCount(s.Substring(chars16, step));
                if (chars16 + step > maxLength || bytes + size > MaxNameBytes) break;
                chars16 += step;
                bytes += size;
            }
            return s.Substring(0, chars16).TrimEnd();
        }

        private static bool IsFinite(Vector3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        private static Vector3 ClampToMap(Vector3 v) => new Vector3(
            Mathf.Clamp(v.x, -MaxHorizontal, MaxHorizontal),
            Mathf.Clamp(v.y, MinHeight, MaxHeight),
            Mathf.Clamp(v.z, -MaxHorizontal, MaxHorizontal));
    }
}
