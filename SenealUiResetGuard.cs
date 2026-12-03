using System;
using System.Reflection;
using HarmonyLib;
using SeneaLUI.Components;
using SeneaLUI.Inv;
using TMPro;
using UnityEngine;

namespace SeneaLHudLayout
{
    /// <summary>
    /// Blocks SeneaL UI's F7 settings "Reset" footer button (restores all SeneaL prefs).
    /// </summary>
    static class SenealUiResetGuard
    {
        const string LabelObjectName = "SeneaLHudLayout_UiResetGuard";

        const string Notice =
            "UI Reset Button Disabled (configurable in SeneaLHudLayout settings)";

        static readonly FieldInfo ResetButton =
            AccessTools.Field(typeof(SettingsView), "_reset");

        static readonly MethodInfo SetEnabled =
            AccessTools.Method(typeof(GoldButton), nameof(GoldButton.SetEnabled), new[] { typeof(bool) });

        static bool _loggedHook;

        public static void Apply(Harmony harmony)
        {
            MethodInfo reset = AccessTools.DeclaredMethod(typeof(SettingsView), "Reset")
                               ?? AccessTools.Method(typeof(SettingsView), "Reset");
            MethodInfo finish = AccessTools.DeclaredMethod(typeof(SettingsView), "Finish")
                                ?? AccessTools.Method(typeof(SettingsView), "Finish");

            if (reset == null || finish == null || ResetButton == null || SetEnabled == null)
            {
                Debug.LogWarning("[SeneaL HUD Layout] Ui reset guard: SeneaL SettingsView hooks were not found.");
                return;
            }

            harmony.Patch(reset, prefix: new HarmonyMethod(typeof(SenealUiResetGuard), nameof(ResetPrefix)));
            harmony.Patch(finish, postfix: new HarmonyMethod(typeof(SenealUiResetGuard), nameof(FinishPostfix)));

            var entry = SeneaLHudLayoutPlugin.DisableSenealUiResetButton;
            if (entry != null)
            {
                entry.SettingChanged += (_, __) => TryRefreshOpenSettings();
            }

            if (!_loggedHook)
            {
                _loggedHook = true;
                Debug.Log("[SeneaL HUD Layout] Ui reset guard: hooked SeneaL F7 settings Reset.");
            }
        }

        static bool GuardOn()
        {
            var entry = SeneaLHudLayoutPlugin.DisableSenealUiResetButton;
            return entry == null || entry.Value;
        }

        static bool ResetPrefix()
        {
            return !GuardOn();
        }

        static void FinishPostfix(SettingsView __instance)
        {
            ApplyVisual(__instance);
        }

        static void TryRefreshOpenSettings()
        {
            Type patches = ModTypes.Find("SeneaL-UI", "SeneaLUI.Patches.InventoryGuiPatches")
                         ?? ModTypes.FindAny("SeneaLUI.Patches.InventoryGuiPatches");
            if (patches == null)
            {
                return;
            }

            FieldInfo settingsField = AccessTools.Field(patches, "Settings");
            if (settingsField == null)
            {
                return;
            }

            var settings = settingsField.GetValue(null) as SettingsView;
            if (settings == null)
            {
                return;
            }

            PropertyInfo shown = AccessTools.Property(typeof(SettingsView), "Shown");
            if (shown != null && shown.GetValue(settings) is bool open && !open)
            {
                return;
            }

            ApplyVisual(settings);
        }

        static void ApplyVisual(SettingsView view)
        {
            if (view == null || ResetButton == null || SetEnabled == null)
            {
                return;
            }

            var reset = ResetButton.GetValue(view) as GoldButton;
            if (reset?.Root == null)
            {
                return;
            }

            bool guard = GuardOn();
            SetEnabled.Invoke(reset, new object[] { !guard });

            TextMeshProUGUI label = EnsureLabel(reset.Root);
            if (label == null)
            {
                return;
            }

            if (!guard)
            {
                label.gameObject.SetActive(false);
                return;
            }

            label.gameObject.SetActive(true);
            label.text = Notice;
            label.color = Color.yellow;
            label.fontSize = 8.5f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.alignment = TextAlignmentOptions.MidlineRight;

            RectTransform labelRt = label.rectTransform;
            RectTransform resetRt = reset.Root;
            RectTransform parent = resetRt.parent as RectTransform;
            if (parent == null)
            {
                return;
            }

            const float gap = 10f;
            const float minLeft = 452f;
            float availableW = Mathf.Max(resetRt.anchoredPosition.x - gap - minLeft, 80f);
            label.ForceMeshUpdate();
            float labelW = Mathf.Min(label.preferredWidth + 4f, availableW);
            float labelH = Mathf.Max(resetRt.sizeDelta.y, label.preferredHeight + 2f);

            labelRt.SetParent(parent, false);
            labelRt.anchorMin = resetRt.anchorMin;
            labelRt.anchorMax = resetRt.anchorMax;
            labelRt.pivot = new Vector2(1f, 0.5f);
            labelRt.sizeDelta = new Vector2(labelW, labelH);
            labelRt.anchoredPosition = new Vector2(
                resetRt.anchoredPosition.x - gap,
                resetRt.anchoredPosition.y - resetRt.sizeDelta.y * 0.5f);
            labelRt.SetAsLastSibling();
        }

        static TextMeshProUGUI EnsureLabel(RectTransform resetRoot)
        {
            Transform parent = resetRoot.parent;
            if (parent == null)
            {
                return null;
            }

            Transform existing = parent.Find(LabelObjectName);
            if (existing != null)
            {
                return existing.GetComponent<TextMeshProUGUI>();
            }

            var go = new GameObject(LabelObjectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var label = go.GetComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            if (TMP_Settings.defaultFontAsset != null)
            {
                label.font = TMP_Settings.defaultFontAsset;
            }

            return label;
        }
    }
}