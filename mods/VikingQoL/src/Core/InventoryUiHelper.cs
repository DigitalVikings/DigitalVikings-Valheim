using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace VikingQoL.Core
{
    internal static class InventoryUiHelper
    {
        private static readonly AccessTools.FieldRef<InventoryGui, Container?> CurrentContainerRef =
            AccessTools.FieldRefAccess<InventoryGui, Container?>("m_currentContainer");

        public static Container? GetOpenContainer(InventoryGui? gui)
        {
            if (gui == null || !gui || !gui.IsContainerOpen())
            {
                return null;
            }

            return CurrentContainerRef(gui);
        }

        public static Button? CreateActionButton(
            InventoryGui gui,
            Transform? parent,
            string name,
            string label,
            Vector2 anchoredPosition,
            float width,
            UnityAction onClick,
            bool anchorAbove = false)
        {
            if (gui == null || gui.m_stackAllButton == null || parent == null)
            {
                return null;
            }

            GameObject go = Object.Instantiate(gui.m_stackAllButton.gameObject, parent, worldPositionStays: false);
            go.name = name;

            RectTransform rect = go.GetComponent<RectTransform>();
            if (anchorAbove)
            {
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 0f);
            }
            else
            {
                rect.anchorMin = new Vector2(0f, 0f);
                rect.anchorMax = new Vector2(0f, 0f);
                rect.pivot = new Vector2(0f, 0f);
            }
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(width, 28f);

            TMP_Text? text = go.GetComponentInChildren<TMP_Text>();
            if (text != null)
            {
                text.text = label;
                text.fontSize = 14f;
            }

            Button btn = go.GetComponent<Button>();
            btn.onClick = new Button.ButtonClickedEvent();
            btn.onClick.AddListener(onClick);
            return btn;
        }
    }
}
