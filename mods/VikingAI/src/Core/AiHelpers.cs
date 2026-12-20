using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace VikingAI.Core
{
    /// <summary>Zero-allocation method delegates for protected BaseAI members and shared NPC speech helpers.</summary>
    public static class AiHelpers
    {
        public delegate bool MoveToFn(BaseAI ai, float dt, Vector3 point, float dist, bool run);
        public delegate void LookAtFn(BaseAI ai, Vector3 point);
        public delegate void SetAlertedFn(BaseAI ai, bool alert);

        private static readonly MoveToFn? _moveTo =
            AccessTools.MethodDelegate<MoveToFn>(AccessTools.Method(typeof(BaseAI), "MoveTo", new[] { typeof(float), typeof(Vector3), typeof(float), typeof(bool) }));

        private static readonly LookAtFn? _lookAt =
            AccessTools.MethodDelegate<LookAtFn>(AccessTools.Method(typeof(BaseAI), "LookAt", new[] { typeof(Vector3) }));

        private static readonly SetAlertedFn? _setAlerted =
            AccessTools.MethodDelegate<SetAlertedFn>(AccessTools.Method(typeof(BaseAI), "SetAlerted", new[] { typeof(bool) }));

        public static bool MoveTo(BaseAI ai, float dt, Vector3 point, float dist, bool run)
        {
            if (ai == null || _moveTo == null) return false;
            return _moveTo(ai, dt, point, dist, run);
        }

        public static void LookAt(BaseAI ai, Vector3 point)
        {
            if (ai == null) return;
            _lookAt?.Invoke(ai, point);
        }

        public static void SetAlerted(BaseAI ai, bool alert)
        {
            if (ai == null) return;
            _setAlerted?.Invoke(ai, alert);
        }

        public static void Say(Character speaker, string text, float duration = 3.5f)
        {
            if (Chat.instance == null || speaker == null) return;
            Chat.instance.SetNpcText(speaker.gameObject, Vector3.up * 1.8f, 20f, duration, speaker.m_name, text, false);
        }

        public static bool PlayerNear(Vector3 pos, float radius)
        {
            List<Player> players = Player.GetAllPlayers();
            float rSq = radius * radius;
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i] != null && (players[i].transform.position - pos).sqrMagnitude <= rSq) return true;
            }
            return false;
        }
    }
}
