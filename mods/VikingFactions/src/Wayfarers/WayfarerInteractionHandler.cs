using UnityEngine;
using VikingAI.Core;
using VikingAI.NPC.Dialogue;
using VikingAI.Profiles;
using VikingFactions.Core;

namespace VikingFactions.Wayfarers
{
    /// <summary>
    /// Handles native [E] Talk and [Shift+E] Inquire interactions on friendly Wayfarers.
    /// Provides dynamic hover text showing activity/mood and displays a lightweight guest dossier.
    /// </summary>
    public sealed class WayfarerInteractionHandler : INpcInteractionHandler
    {
        public string Id => "VikingFactions.WayfarerInteraction";

        private static readonly string[] _contentLines =
        {
            "May the Aesir bless your hall, chieftain. A warm hearth and a full bowl are rare gifts in these wilds.",
            "A fine roof against the wind. It does a voyager's heart good to sit by your fire.",
            "May fair winds fill your sails. This hall is an oasis in the untamed wilderness."
        };

        private static readonly string[] _hungryLines =
        {
            "The journey was long and my stomach rumbles. Do you have any spare bread or roasted meat in your chests?",
            "A grand hearth, but your larders seem bare. A traveler cannot walk far on an empty belly.",
            "Pardon me, friend, but is there any food to spare in the hall chests?"
        };

        private static readonly string[] _noBedLines =
        {
            "The night frost bites through these rags. Is there an empty bunk where a traveler may rest until dawn?",
            "The shadows lengthen and my legs grow heavy. I am searching for a spare bed in your hall tonight.",
            "Sleeping on cold floorboards again, it seems... unless there is a spare cot nearby?"
        };

        private static readonly string[] _coldLines =
        {
            "The chill seeps deep into these old bones. Without firewood, even the grandest longhouse is a drafty tomb.",
            "The hearth has grown cold, chieftain. A traveler needs warmth to weather the night."
        };

        public bool CanInteract(Character npc, AgentBehaviorProfile profile, Player player)
        {
            return WayfarerBrainModule.IsWayfarer(npc, out _);
        }

        public string GetHoverSuffix(Character npc, AgentBehaviorProfile profile, Player player)
        {
            if (!WayfarerBrainModule.IsWayfarer(npc, out ZDO zdo)) return "";

            int state = zdo.GetInt(FactionKeys.WfState, 0);
            int mood = zdo.GetInt(FactionKeys.WfMood, 0);

            string activity = state switch
            {
                0 => "Approaching the settlement",
                2 => "Departing the settlement",
                _ => GetVisitingActivity(npc, zdo)
            };

            string moodText = mood switch
            {
                < 0 => "<color=orange>Hungry (Larders empty)</color>",
                > 0 => "<color=#98FB98>Content (Well fed & warm)</color>",
                _   => "Resting traveler"
            };

            return $"Status: {activity}\nMood: {moodText}\n[<color=yellow><b>$KEY_Use</b></color>] Talk\n[<color=yellow><b>Shift+$KEY_Use</b></color>] Inquire";
        }

        public bool OnInteract(Character npc, AgentBehaviorProfile profile, Player player, bool hold, bool alt)
        {
            if (hold) return false;
            if (!WayfarerBrainModule.IsWayfarer(npc, out ZDO zdo)) return false;

            if (alt)
            {
                ShowInquireReport(npc, zdo);
            }
            else
            {
                SpeakContextualDialogue(npc, zdo, player);
            }
            return true;
        }

        public bool OnUseItem(Character npc, AgentBehaviorProfile profile, Player player, ItemDrop.ItemData item)
        {
            if (item == null || player == null || !WayfarerBrainModule.IsWayfarer(npc, out ZDO zdo)) return false;

            // Direct gift of food / rations
            if (item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Consumable)
            {
                player.GetInventory().RemoveOneItem(item);
                int mood = zdo.GetInt(FactionKeys.WfMood, 0);
                zdo.Set(FactionKeys.WfMood, Mathf.Max(1, mood + 1));
                AiHelpers.Say(npc, $"Thank you, friend! {item.m_shared.m_name} warms a traveler's soul.");
                player.Message(MessageHud.MessageType.TopLeft, $"Offered {item.m_shared.m_name} to {npc.GetHoverName()}");
                return true;
            }

            // Gift of coins / silver
            if (item.m_shared.m_name == "$item_coins" || item.m_shared.m_name.IndexOf("coin", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                player.GetInventory().RemoveOneItem(item);
                int mood = zdo.GetInt(FactionKeys.WfMood, 0);
                zdo.Set(FactionKeys.WfMood, mood + 2);
                AiHelpers.Say(npc, "A generous gift, chieftain! May your coffers ever overflow.");
                player.Message(MessageHud.MessageType.TopLeft, $"Gave coin to {npc.GetHoverName()}");
                return true;
            }

            return false;
        }

        private static string GetVisitingActivity(Character npc, ZDO zdo)
        {
            if (EnvMan.instance != null && EnvMan.IsNight())
            {
                return zdo.GetBool(ZDOVars.s_inBed, false)
                    ? "Sleeping in bunk"
                    : "Seeking a bed for the night";
            }

            int mood = zdo.GetInt(FactionKeys.WfMood, 0);
            if (mood < 0) return "Searching larders for food";

            return "Warming by the hearth";
        }

        private static void SpeakContextualDialogue(Character npc, ZDO zdo, Player player)
        {
            BaseAI ai = npc.GetBaseAI();
            if (ai != null)
            {
                ai.StopMoving();
                AiHelpers.LookAt(ai, player.transform.position);
            }

            int state = zdo.GetInt(FactionKeys.WfState, 0);
            if (state == 0)
            {
                AiHelpers.Say(npc, "Hail! I saw the smoke of your chimney. May a weary traveler share your hearth for a time?");
                return;
            }

            if (state == 2)
            {
                AiHelpers.Say(npc, "The hearth is cold, friend. I must get back on the road before dusk.");
                return;
            }

            int mood = zdo.GetInt(FactionKeys.WfMood, 0);
            if (mood < 0)
            {
                AiHelpers.Say(npc, _hungryLines[Random.Range(0, _hungryLines.Length)]);
                return;
            }

            if (EnvMan.instance != null && EnvMan.IsNight() && !zdo.GetBool(ZDOVars.s_inBed, false))
            {
                AiHelpers.Say(npc, _noBedLines[Random.Range(0, _noBedLines.Length)]);
                return;
            }

            if (HospitalityScanner.EvaluateComfortNear(npc.transform.position) <= 0)
            {
                AiHelpers.Say(npc, _coldLines[Random.Range(0, _coldLines.Length)]);
                return;
            }

            AiHelpers.Say(npc, _contentLines[Random.Range(0, _contentLines.Length)]);
        }

        private static void ShowInquireReport(Character npc, ZDO zdo)
        {
            int state = zdo.GetInt(FactionKeys.WfState, 0);
            int mood = zdo.GetInt(FactionKeys.WfMood, 0);
            double now = ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0;
            float since = zdo.GetFloat(FactionKeys.WfSince, (float)now);
            int minutesVisited = Mathf.Max(0, (int)((now - since) / 60));

            string statusStr = state switch
            {
                0 => "Traveling toward your mead hall",
                1 => "Guest at your hearth",
                2 => "Departing back into the wild",
                _ => "Visiting"
            };

            string hungerStr = mood switch
            {
                < 0 => "<color=orange>Starving</color> (Needs food in nearby chests)",
                > 0 => "<color=#98FB98>Satiated</color> (Well fed from hall larders)",
                _   => "Rations holding"
            };

            int comfort = HospitalityScanner.EvaluateComfortNear(npc.transform.position);
            string comfortStr = comfort > 0
                ? $"<color=#98FB98>Warm & Sheltered</color> (Comfort {comfort})"
                : "<color=orange>Cold</color> (Fireplace needs wood)";

            bool isNight = EnvMan.instance != null && EnvMan.IsNight();
            string restStr = isNight
                ? (zdo.GetBool(ZDOVars.s_inBed, false) ? "<color=#98FB98>Resting</color> (Bunk reserved)" : "<color=orange>Weary</color> (Needs an empty bed)")
                : "Resting by the fire";

            string dossier =
                $"<color=#E0D0B0><b>Wayfarer Guest Dossier</b></color>\n\n" +
                $"<b>Status:</b> {statusStr}\n" +
                $"<b>Time at Hearth:</b> {minutesVisited} minutes\n" +
                $"<b>Larder & Food:</b> {hungerStr}\n" +
                $"<b>Hearth Fire:</b> {comfortStr}\n" +
                $"<b>Rest:</b> {restStr}\n\n" +
                $"<i>\"May Odin smile upon the hall that shelters the voyager.\"</i>";

            if (TextViewer.instance != null)
            {
                TextViewer.instance.ShowText(TextViewer.Style.Raven, "Wayfarer's Report", dossier, autoHide: true);
            }
        }
    }
}
