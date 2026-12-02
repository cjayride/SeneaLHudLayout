using System;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace SeneaLHudLayout
{
    /// <summary>
    /// Active / Passive tabs on SeneaL's SkillsReworked skills window.
    /// </summary>
    static class SkillsReworkedTabs
    {
        const string SkillsReworkedGuid = "M2Valheim.SkillsReworked";
        const float TabH = 28f;
        const float TabGap = 10f;
        const float XpBarLocalY = 44f;
        const float XpBarH = 8f;
        const float TabPad = 16f;
        const float TabBelow = 6f;
        const float TabBlock = TabH + TabPad + TabBelow;
        const float TallMaxH = 980f;
        const float FooterBtns = 44f;
        const float BtnGap = 6f;

        static readonly Color SelectedText = new Color(0.902f, 0.78f, 0.486f, 1f);
        static readonly Color IdleText = new Color(0.71f, 0.69f, 0.61f, 1f);

        static Type _viewType;
        static Type _srType;
        static Type _goldType;
        static FieldInfo _dlgField;
        static FieldInfo _panelField;
        static FieldInfo _innerW;
        static FieldInfo _layoutKey;
        static FieldInfo _dirty;
        static FieldInfo _snap;
        static FieldInfo _wasOpen;
        static FieldInfo _listField;
        static FieldInfo _listContent;
        static FieldInfo _listTop;
        static FieldInfo _listH;
        static FieldInfo _btnY;
        static FieldInfo _apply;
        static FieldInfo _reset;
        static FieldInfo _prestige;
        static FieldInfo _goldRoot;
        static PropertyInfo _goldText;
        static PropertyInfo _contentTop;
        static MethodInfo _setLabel;
        static MethodInfo _setWidth;
        static MethodInfo _setSize;
        static MethodInfo _listPlace;
        static MethodInfo _setContentHeight;
        static MethodInfo _layoutButtons;
        static MethodInfo _isActiveSkill;
        static ConstructorInfo _goldCtor;

        static object _view;
        static object _activeBtn;
        static object _passiveBtn;
        static bool _passive;
        static bool _logged;
        static float _lockedPanel;
        static float _lockedListH;

        public static void Apply(Harmony harmony)
        {
            if (!Chainloader.PluginInfos.ContainsKey(SkillsReworkedGuid))
            {
                return;
            }

            _viewType = ModTypes.Find("SeneaL-UI", "SeneaLUI.Inv.SkillsView") ??
                        ModTypes.FindAny("SeneaLUI.Inv.SkillsView");
            _srType = ModTypes.Find("SeneaL-UI", "SeneaLUI.Mods.Sr") ??
                      ModTypes.FindAny("SeneaLUI.Mods.Sr");
            if (_viewType == null || _srType == null)
            {
                return;
            }

            MethodInfo kind = ModTypes.Method(_srType, "Kind", new[] { typeof(Skills.SkillType) });
            MethodInfo ensure = ModTypes.Method(_viewType, "EnsureSr");
            MethodInfo refresh = ModTypes.Method(_viewType, "RefreshSr", new[] { typeof(Player) });
            MethodInfo tick = ModTypes.Method(_viewType, "TickSr", new[] { typeof(Player) });
            if (kind == null || ensure == null || refresh == null)
            {
                Debug.LogWarning("[SeneaL HUD Layout] SkillsReworked tabs: SeneaL SkillsView/Sr hooks were not found.");
                return;
            }

            harmony.Patch(kind, postfix: new HarmonyMethod(typeof(SkillsReworkedTabs), nameof(AfterKind)));
            harmony.Patch(ensure, postfix: new HarmonyMethod(typeof(SkillsReworkedTabs), nameof(AfterEnsure)));
            harmony.Patch(refresh, postfix: new HarmonyMethod(typeof(SkillsReworkedTabs), nameof(AfterRefresh)));
            if (tick != null)
            {
                harmony.Patch(tick, postfix: new HarmonyMethod(typeof(SkillsReworkedTabs), nameof(AfterTick)));
            }

            Type cat = ModTypes.Find("SkillsReworked", "SkillsReworked.Systems.Progression.SkillCategoryService");
            _isActiveSkill = cat == null ? null : ModTypes.Method(cat, "IsActiveSkill", new[] { typeof(Skills.SkillType) });

            if (!_logged)
            {
                _logged = true;
                Debug.Log("[SeneaL HUD Layout] SkillsReworked Active/Passive tabs hooked.");
            }
        }

        public static void OnToggleChanged()
        {
            if (!Enabled())
            {
                _passive = false;
                SetButtonsVisible(false);
            }

            Invalidate();
        }

        static bool Enabled()
        {
            return SeneaLHudLayoutPlugin.SplitSkillsReworkedTabs == null
                || SeneaLHudLayoutPlugin.SplitSkillsReworkedTabs.Value;
        }

        static void AfterKind(Skills.SkillType t, ref int __result)
        {
            if (!Enabled() || __result == 0 || __result == 1)
            {
                return;
            }

            bool active = IsActive(__result, t);
            if (_passive)
            {
                if (active)
                {
                    __result = 0;
                }
            }
            else if (!active)
            {
                __result = 0;
            }
        }

        static bool IsActive(int kind, Skills.SkillType t)
        {
            if (_isActiveSkill != null)
            {
                try
                {
                    return (bool)_isActiveSkill.Invoke(null, new object[] { t });
                }
                catch (Exception)
                {
                }
            }

            return kind == 2 || kind == 3;
        }

        static void AfterEnsure(object __instance)
        {
            _view = __instance;
            if (!Enabled())
            {
                return;
            }

            EnsureButtons(__instance);
            PlaceButtons(__instance);
            Paint();
        }

        static void AfterTick(object __instance)
        {
            if (_wasOpen != null && !(bool)_wasOpen.GetValue(__instance))
            {
                ClearLayoutLock();
            }
        }

        static void ClearLayoutLock()
        {
            _lockedPanel = 0f;
            _lockedListH = 0f;
        }

        static void AfterRefresh(object __instance)
        {
            _view = __instance;
            if (!Enabled())
            {
                SetButtonsVisible(false);
                return;
            }

            StretchWindow(__instance);
            EnsureButtons(__instance);
            PlaceButtons(__instance);
            SetButtonsVisible(true);
            Paint();
        }

        static bool EnsureTypes()
        {
            if (_goldCtor != null && _dlgField != null && _panelField != null)
            {
                return true;
            }

            _goldType = _goldType ??
                        ModTypes.Find("SeneaL-UI", "SeneaLUI.Components.GoldButton") ??
                        ModTypes.FindAny("SeneaLUI.Components.GoldButton");
            Type dialogType = ModTypes.Find("SeneaL-UI", "SeneaLUI.Components.Dialog") ??
                              ModTypes.FindAny("SeneaLUI.Components.Dialog");
            Type scrollType = ModTypes.Find("SeneaL-UI", "SeneaLUI.Components.ScrollBox") ??
                              ModTypes.FindAny("SeneaLUI.Components.ScrollBox");
            if (_goldType == null || _viewType == null || dialogType == null)
            {
                return false;
            }

            _dlgField = ModTypes.Field(_viewType, "_dlg");
            _panelField = ModTypes.Field(dialogType, "Panel");
            _innerW = ModTypes.Field(_viewType, "_innerW");
            _layoutKey = ModTypes.Field(_viewType, "_layoutKey");
            _dirty = ModTypes.Field(_viewType, "_dirty");
            _snap = ModTypes.Field(_viewType, "_snap");
            _wasOpen = ModTypes.Field(_viewType, "_wasOpen");
            _listField = ModTypes.Field(_viewType, "_list");
            _listTop = ModTypes.Field(_viewType, "_listTop");
            _listH = ModTypes.Field(_viewType, "_listH");
            _btnY = ModTypes.Field(_viewType, "_btnY");
            _apply = ModTypes.Field(_viewType, "_apply");
            _reset = ModTypes.Field(_viewType, "_reset");
            _prestige = ModTypes.Field(_viewType, "_prestige");
            _goldRoot = ModTypes.Field(_goldType, "Root");
            _goldText = _goldType.GetProperty("Text", BindingFlags.Instance | BindingFlags.Public);
            _contentTop = dialogType.GetProperty("ContentTop", BindingFlags.Instance | BindingFlags.Public);
            _setLabel = ModTypes.Method(_goldType, "SetLabel", new[] { typeof(string) });
            _setWidth = ModTypes.Method(_goldType, "SetWidth", new[] { typeof(float) });
            _setSize = ModTypes.Method(dialogType, "SetSize", new[] { typeof(float), typeof(float) });
            _listPlace = scrollType == null ? null : ModTypes.Method(scrollType, "Place");
            _setContentHeight = scrollType == null
                ? null
                : ModTypes.Method(scrollType, "SetContentHeight", new[] { typeof(float) });
            _listContent = scrollType == null ? null : ModTypes.Field(scrollType, "Content");
            _layoutButtons = ModTypes.Method(_viewType, "LayoutButtons", new[] { typeof(bool), typeof(bool) });
            foreach (ConstructorInfo ctor in _goldType.GetConstructors())
            {
                ParameterInfo[] p = ctor.GetParameters();
                if (p.Length >= 4 && p[0].ParameterType == typeof(Transform) &&
                    p[3].ParameterType == typeof(Action))
                {
                    _goldCtor = ctor;
                    break;
                }
            }

            return _goldCtor != null && _dlgField != null && _panelField != null && _goldRoot != null;
        }

        static void StretchWindow(object view)
        {
            if (!EnsureTypes() || _listTop == null || _listH == null || _setSize == null)
            {
                return;
            }

            object dlg = _dlgField.GetValue(view);
            if (dlg == null)
            {
                return;
            }

            float top = ContentTop(dlg);
            float inner = _innerW != null ? (float)_innerW.GetValue(view) : 584f;
            bool any = ButtonOn(_apply);
            bool prestige = ButtonOn(_prestige);
            float footer = (any || prestige) ? FooterBtns : 0f;
            float newTop = top + 74f + TabBlock;
            float chrome = 18f + 50f + 28f;
            object list = _listField != null ? _listField.GetValue(view) : null;
            float contentH = ListContentHeight(list);
            float needed = newTop + contentH + footer + chrome;
            float newPanel;
            float newListH;
            if (_lockedPanel < 1f)
            {
                newPanel = Mathf.Clamp(needed, 360f, TallMaxH);
                newListH = Mathf.Min(contentH, newPanel - newTop - footer - chrome);
                if (newListH < 80f)
                {
                    newListH = 80f;
                }

                _lockedPanel = newPanel;
                _lockedListH = newListH;
            }
            else
            {
                newPanel = _lockedPanel;
                newListH = _lockedListH;
            }

            _setSize.Invoke(dlg, new object[] { 640f, newPanel });
            _listTop.SetValue(view, newTop);
            _listH.SetValue(view, newListH);
            if (_btnY != null)
            {
                _btnY.SetValue(view, newTop + newListH + BtnGap);
            }

            if (list != null && _listPlace != null)
            {
                _listPlace.Invoke(list, new object[] { 28f, newTop, inner, newListH, 6f });
            }

            if (list != null && _setContentHeight != null)
            {
                _setContentHeight.Invoke(list, new object[] { contentH });
            }

            if (_layoutButtons != null)
            {
                _layoutButtons.Invoke(view, new object[] { any, prestige });
            }
        }

        static float ListContentHeight(object list)
        {
            if (list == null || _listContent == null)
            {
                return 200f;
            }

            RectTransform content = _listContent.GetValue(list) as RectTransform;
            if (content == null)
            {
                return 200f;
            }

            return Mathf.Max(0f, content.sizeDelta.y);
        }

        static float ContentTop(object dlg)
        {
            if (_contentTop == null)
            {
                return 74f;
            }

            return (float)_contentTop.GetValue(dlg);
        }

        static bool ButtonOn(FieldInfo field)
        {
            if (field == null || _view == null || _goldRoot == null)
            {
                return false;
            }

            object btn = field.GetValue(_view);
            if (btn == null)
            {
                return false;
            }

            RectTransform root = _goldRoot.GetValue(btn) as RectTransform;
            return root != null && root.gameObject.activeSelf;
        }

        static void EnsureButtons(object view)
        {
            if (_activeBtn != null && _passiveBtn != null)
            {
                return;
            }

            if (!EnsureTypes())
            {
                return;
            }

            object dlg = _dlgField.GetValue(view);
            if (dlg == null)
            {
                return;
            }

            RectTransform panel = _panelField.GetValue(dlg) as RectTransform;
            if (panel == null)
            {
                return;
            }

            _activeBtn = MakeButton(panel, "sr_tab_active", false);
            _passiveBtn = MakeButton(panel, "sr_tab_passive", true);
        }

        static object MakeButton(RectTransform panel, string name, bool passive)
        {
            ParameterInfo[] p = _goldCtor.GetParameters();
            object[] args = new object[p.Length];
            args[0] = panel;
            args[1] = name;
            args[2] = 140f;
            args[3] = (Action)(() => Select(passive));
            for (int i = 4; i < p.Length; i++)
            {
                if (p[i].ParameterType == typeof(int))
                {
                    args[i] = 32;
                }
                else if (p[i].ParameterType == typeof(bool))
                {
                    args[i] = true;
                }
                else if (p[i].HasDefaultValue)
                {
                    args[i] = p[i].DefaultValue;
                }
                else
                {
                    args[i] = null;
                }
            }

            return _goldCtor.Invoke(args);
        }

        static void Select(bool passive)
        {
            if (_passive == passive)
            {
                return;
            }

            _passive = passive;
            Paint();
            Invalidate();
            if (_view != null)
            {
                StretchWindow(_view);
            }
        }

        static void Invalidate()
        {
            if (_view == null)
            {
                return;
            }

            if (_layoutKey != null)
            {
                _layoutKey.SetValue(_view, -1);
            }

            if (_dirty != null)
            {
                _dirty.SetValue(_view, true);
            }

            if (_snap != null)
            {
                _snap.SetValue(_view, true);
            }
        }

        static void PlaceButtons(object view)
        {
            if (_activeBtn == null || !EnsureTypes())
            {
                return;
            }

            object dlg = _dlgField.GetValue(view);
            if (dlg == null)
            {
                return;
            }

            float inner = _innerW != null ? (float)_innerW.GetValue(view) : 584f;
            float top = ContentTop(dlg);
            float y = top + XpBarLocalY + XpBarH + TabPad;
            float w = (inner - TabGap) * 0.5f;
            PlaceOne(view, _activeBtn, 28f, y, w, "Active");
            PlaceOne(view, _passiveBtn, 28f + w + TabGap, y, w, "Passive");
        }

        static void PlaceOne(object view, object btn, float x, float y, float w, string label)
        {
            if (btn == null)
            {
                return;
            }

            if (_setWidth != null)
            {
                _setWidth.Invoke(btn, new object[] { w });
            }

            RectTransform root = _goldRoot.GetValue(btn) as RectTransform;
            if (root != null)
            {
                root.SetParent(PanelOf(view), false);
                root.anchoredPosition = new Vector2(x, -y);
                root.sizeDelta = new Vector2(w, 32f);
            }

            if (_setLabel != null)
            {
                _setLabel.Invoke(btn, new object[] { label });
            }

            StyleTabLabel(btn);
        }

        static RectTransform PanelOf(object view)
        {
            object dlg = _dlgField.GetValue(view);
            return dlg == null ? null : _panelField.GetValue(dlg) as RectTransform;
        }

        static void StyleTabLabel(object btn)
        {
            if (btn == null || _goldText == null)
            {
                return;
            }

            TMPro.TMP_Text text = _goldText.GetValue(btn) as TMPro.TMP_Text;
            if (text == null)
            {
                return;
            }

            text.fontStyle = TMPro.FontStyles.Normal;
            text.margin = new Vector4(0f, 0f, 0f, 2f);
            text.enableAutoSizing = false;
            text.overflowMode = TMPro.TextOverflowModes.Overflow;
        }

        static void Paint()
        {
            ColorOne(_activeBtn, !_passive);
            ColorOne(_passiveBtn, _passive);
        }

        static void ColorOne(object btn, bool on)
        {
            if (btn == null || _goldText == null)
            {
                return;
            }

            TMPro.TMP_Text text = _goldText.GetValue(btn) as TMPro.TMP_Text;
            if (text != null)
            {
                text.color = on ? SelectedText : IdleText;
            }
        }

        static void SetButtonsVisible(bool on)
        {
            Show(_activeBtn, on);
            Show(_passiveBtn, on);
        }

        static void Show(object btn, bool on)
        {
            if (btn == null || _goldRoot == null)
            {
                return;
            }

            RectTransform root = _goldRoot.GetValue(btn) as RectTransform;
            if (root != null)
            {
                root.gameObject.SetActive(on);
            }
        }

    }
}
