using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.Gameplay;
using OutbreakCommander.Networking;
using OutbreakCommander.Units;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.UI
{
    /// <summary>Bausteine für die per Code erzeugte Oberfläche (Panels, Texte, Knöpfe, Eingabefelder, Layout).</summary>
    public partial class GameHudController
    {
        private RectTransform CreatePanel(string name, Transform parent, Color fillColor, Color borderColor)
        {
            var go = new GameObject(name);
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = _whiteSprite;
            img.color = fillColor;
            var outline = go.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return rect;
        }

        private TextMeshProUGUI CreateLabel(Transform parent, string name, Vector2 pos, Vector2 size, string text, int fontSize, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name);
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private UnityEngine.UI.Button CreateButton(Transform parent, string name, string labelText, Color bg, Color textColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = _whiteSprite;
            img.color = bg;

            var outline = go.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = Palette.UiBorder;
            outline.effectDistance = new Vector2(1f, -1f);

            var btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var lbl = new GameObject("Label");
            var lRect = lbl.AddComponent<RectTransform>();
            lRect.SetParent(rect, false);
            Stretch(lRect);
            var tmp = lbl.AddComponent<TextMeshProUGUI>();
            tmp.text = labelText;
            tmp.fontSize = 13;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = textColor;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            return btn;
        }

        private TMP_InputField CreateInputField(Transform parent, string name, string placeholderText, Vector2 posFromBottomLeft, Vector2 size)
        {
            var go = new GameObject(name);
            var r = go.AddComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.zero;
            r.pivot = Vector2.zero;
            r.anchoredPosition = posFromBottomLeft;
            r.sizeDelta = size;

            var bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = _whiteSprite;
            bg.color = Palette.ShadowDeep;
            var outline = go.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = Palette.UiBorder;
            outline.effectDistance = new Vector2(1.2f, -1.2f);

            var areaGo = new GameObject("TextArea");
            var areaRect = areaGo.AddComponent<RectTransform>();
            areaRect.SetParent(r, false);
            Stretch(areaRect);
            areaRect.offsetMin = new Vector2(8f, 4f);
            areaRect.offsetMax = new Vector2(-8f, -4f);
            areaGo.AddComponent<UnityEngine.UI.RectMask2D>();

            var phGo = new GameObject("Placeholder");
            var phRect = phGo.AddComponent<RectTransform>();
            phRect.SetParent(areaRect, false);
            Stretch(phRect);
            var phTmp = phGo.AddComponent<TextMeshProUGUI>();
            phTmp.text = placeholderText;
            phTmp.fontSize = 14;
            phTmp.color = Palette.UiTextMuted;
            phTmp.alignment = TextAlignmentOptions.MidlineLeft;

            var txtGo = new GameObject("Text");
            var txtRect = txtGo.AddComponent<RectTransform>();
            txtRect.SetParent(areaRect, false);
            Stretch(txtRect);
            var txtTmp = txtGo.AddComponent<TextMeshProUGUI>();
            txtTmp.fontSize = 16;
            txtTmp.fontStyle = FontStyles.Bold;
            txtTmp.color = Palette.EnergyAccent;
            txtTmp.alignment = TextAlignmentOptions.MidlineLeft;

            var input = go.AddComponent<TMP_InputField>();
            input.textViewport = areaRect;
            input.textComponent = txtTmp;
            input.placeholder = phTmp;
            input.characterLimit = 18;
            return input;
        }

        private static void PlaceButton(UnityEngine.UI.Button btn, Vector2 posFromBottomLeft, Vector2 size)
        {
            var r = btn.GetComponent<RectTransform>();
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.zero;
            r.pivot = Vector2.zero;
            r.anchoredPosition = posFromBottomLeft;
            r.sizeDelta = size;
        }

        private static void CenterButton(UnityEngine.UI.Button btn, Vector2 posFromTopCenter, Vector2 size)
        {
            var r = btn.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0.5f, 1f);
            r.anchorMax = new Vector2(0.5f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = posFromTopCenter;
            r.sizeDelta = size;
        }

        private static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }
    }
}
