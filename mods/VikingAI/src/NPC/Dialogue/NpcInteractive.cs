using UnityEngine;
using VikingAI.Profiles;

namespace VikingAI.NPC.Dialogue
{
    /// <summary>
    /// Attached to Custom Humanoid NPCs by HumanoidPrefabBuilder.
    /// Implements Valheim's native Interactable interface to route [E] interactions
    /// directly to VikingAI's NpcInteractionRegistry.
    /// </summary>
    public class NpcInteractive : MonoBehaviour, Interactable, Hoverable
    {
        private Character? _character;

        private void Awake()
        {
            _character = GetComponent<Character>();
        }

        public string GetHoverText()
        {
            return _character != null ? _character.GetHoverText() : "";
        }

        public string GetHoverName()
        {
            return _character != null ? _character.GetHoverName() : "";
        }

        public float GetHoverOffset() => 0f;

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (user is not Player player || _character == null || _character.IsDead()) return false;
            AgentBehaviorProfile profile = AgentProfileRegistry.GetProfile(_character);
            return NpcInteractionRegistry.HandleInteract(_character, profile, player, hold, alt);
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            if (user is not Player player || _character == null || _character.IsDead() || item == null) return false;
            AgentBehaviorProfile profile = AgentProfileRegistry.GetProfile(_character);
            return NpcInteractionRegistry.HandleUseItem(_character, profile, player, item);
        }
    }
}
