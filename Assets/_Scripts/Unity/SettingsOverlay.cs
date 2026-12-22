using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    /// <summary>
    /// The settings screen behind the gear: language, Reduce Motion, Reduce Flashing and the link to the Impressum.
    /// Usage: <c>var settings = SettingsOverlay.Create(canvas, theme, openImpressum); settings.Open();</c>
    /// </summary>
    public class SettingsOverlay : MonoBehaviour
    {
        private SmoothPanel _de, _en, _motion, _flashing;
        private TMP_Text _deLabel, _enLabel, _motionLabel, _flashingLabel;

        private void OnEnable() => Loc.LanguageChanged += Refresh;
        private void OnDisable() => Loc.LanguageChanged -= Refresh;

        /// <summary>Shows the overlay with the current values.</summary>
        public void Open()
        {
            Refresh();
            gameObject.SetActive(true);
        }

        /// <summary>Builds the (hidden) overlay on the full canvas, so its dimming also covers the unsafe edges.</summary>
        public static SettingsOverlay Create(Transform canvas, UiTheme theme, Action openImpressum)
        {
            var go = new GameObject("Settings", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(SettingsOverlay));
            go.transform.SetParent(canvas, false);
            var overlay = go.GetComponent<SettingsOverlay>();
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = UiStyle.Scrim; // dims and blocks taps behind it

            var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(SmoothPanel));
            panelGo.transform.SetParent(rect, false);
            var panelRect = (RectTransform)panelGo.transform;
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(960, 1040);
            var panel = panelGo.GetComponent<SmoothPanel>();
            panel.material = theme.smoothPanel; panel.raycastTarget = false;
            panel.Style(UiStyle.SurfaceRaised, UiStyle.Surface, UiStyle.Border, UiStyle.CornerRadius, 2f, 20f, 0.4f);

            var top = new Vector2(0.5f, 1f);
            Label(panelRect, "Title", UiStyle.H1, top, -100f, new Vector2(860, 100), "settings.title", theme.titleFont);
            Label(panelRect, "LanguageLabel", UiStyle.Body, top, -200f, new Vector2(860, 70), "settings.language");

            overlay._de = overlay.Choice(panelRect, theme, top, new Vector2(-200f, -300f), "lang.de", out overlay._deLabel, () => Loc.SetLanguage(Language.German));
            overlay._en = overlay.Choice(panelRect, theme, top, new Vector2(200f, -300f), "lang.en", out overlay._enLabel, () => Loc.SetLanguage(Language.English));

            var motion = Label(panelRect, "MotionLabel", UiStyle.Body, top, -480f, new Vector2(520, 120), "settings.reduceMotion");
            motion.rectTransform.anchoredPosition = new Vector2(-170f, -480f);
            motion.alignment = TextAlignmentOptions.Left;
            overlay._motion = overlay.Choice(panelRect, theme, top, new Vector2(300f, -480f), null, out overlay._motionLabel, () => { GameSettings.ReduceMotion = !GameSettings.ReduceMotion; overlay.Refresh(); }, 240f);

            var flashing = Label(panelRect, "FlashingLabel", UiStyle.Body, top, -630f, new Vector2(520, 120), "settings.reduceFlashing");
            flashing.rectTransform.anchoredPosition = new Vector2(-170f, -630f);
            flashing.alignment = TextAlignmentOptions.Left;
            overlay._flashing = overlay.Choice(panelRect, theme, top, new Vector2(300f, -630f), null, out overlay._flashingLabel, () => { GameSettings.ReduceFlashing = !GameSettings.ReduceFlashing; overlay.Refresh(); }, 240f);

            var impressum = MainMenu.AddButton("Impressum", panelRect, theme, new Vector2(600, UiStyle.MinTouch), top);
            ((RectTransform)impressum.transform).anchoredPosition = new Vector2(0, -800f);
            Paint(impressum.GetComponent<SmoothPanel>(), false);
            var impressumLabel = MainMenu.AddText("Label", (RectTransform)impressum.transform, UiStyle.Body, UiStyle.Text, new Vector2(0.5f, 0.5f), new Vector2(560, 100), theme.titleFont);
            LocalizedText.Bind(impressumLabel, () => Loc.Get("legal.link"));
            impressum.onClick.AddListener(() => openImpressum());

            var close = MainMenu.AddButton("Close", panelRect, theme, new Vector2(460, UiStyle.MinTouch), new Vector2(0.5f, 0f));
            ((RectTransform)close.transform).anchoredPosition = new Vector2(0, 90);
            var closeLabel = MainMenu.AddText("Label", (RectTransform)close.transform, UiStyle.H1, UiStyle.AccentText, new Vector2(0.5f, 0.5f), new Vector2(420, 100), theme.titleFont);
            LocalizedText.Bind(closeLabel, () => Loc.Get("legal.close"));
            close.onClick.AddListener(() => go.SetActive(false));

            go.SetActive(false);
            return overlay;
        }

        // A button that is "on" (gold) or "off" (glass): the active language, a switched-on toggle. A null key means the label is set in Refresh.
        private SmoothPanel Choice(RectTransform parent, UiTheme theme, Vector2 anchor, Vector2 position, string key, out TMP_Text label, Action onClick, float width = 380f)
        {
            var button = MainMenu.AddButton("Choice", parent, theme, new Vector2(width, UiStyle.MinTouch), anchor);
            ((RectTransform)button.transform).anchoredPosition = position;
            label = MainMenu.AddText("Label", (RectTransform)button.transform, UiStyle.Body, UiStyle.Text, new Vector2(0.5f, 0.5f), new Vector2(width - 20f, 100), theme.titleFont); // everything tappable is Cinzel
            if (key != null) label.text = Loc.Get(key); // endonyms: Refresh keeps them current
            button.onClick.AddListener(() => onClick());
            return button.GetComponent<SmoothPanel>();
        }

        private static TMP_Text Label(RectTransform parent, string name, int size, Vector2 anchor, float y, Vector2 sizeDelta, string key, TMP_FontAsset font = null)
        {
            var text = MainMenu.AddText(name, parent, size, UiStyle.Text, anchor, sizeDelta, font);
            text.rectTransform.anchoredPosition = new Vector2(0, y);
            LocalizedText.Bind(text, () => Loc.Get(key));
            return text;
        }

        private static void Paint(SmoothPanel panel, bool active)
        {
            if (active) panel.StyleGold();
            else panel.Style(UiStyle.SurfaceRaised, UiStyle.Surface, UiStyle.Border, UiStyle.CornerRadius, 2f, 20f, 0.4f);
        }

        private static void Show(SmoothPanel panel, TMP_Text label, bool active)
        {
            Paint(panel, active);
            label.color = active ? UiStyle.AccentText : UiStyle.Text;
        }

        // Re-reads every value; also runs when the language changes while the overlay is open.
        private void Refresh()
        {
            _deLabel.text = Loc.Get("lang.de"); _enLabel.text = Loc.Get("lang.en");
            Show(_de, _deLabel, Loc.Current == Language.German);
            Show(_en, _enLabel, Loc.Current == Language.English);
            _motionLabel.text = Loc.Get(GameSettings.ReduceMotion ? "settings.on" : "settings.off");
            Show(_motion, _motionLabel, GameSettings.ReduceMotion);
            _flashingLabel.text = Loc.Get(GameSettings.ReduceFlashing ? "settings.on" : "settings.off");
            Show(_flashing, _flashingLabel, GameSettings.ReduceFlashing);
        }
    }
}
