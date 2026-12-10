using TMPro;
using UnityEngine;

public enum UiTextRole { Body, Interface, Title, Number }

/// <summary>Shared font assets and spacing for the 320 × 180 UI layout.</summary>
[CreateAssetMenu(menuName = "Shadow of the Fallen/Typography")]
public sealed class UiTypography : ScriptableObject
{
    [SerializeField] private TMP_FontAsset title, body, number;
    [SerializeField, Min(0)] private float vietnameseLineSpacing = 6;
    private static UiTypography active;

    private static UiTypography Active =>
        active != null ? active : active = Resources.Load<UiTypography>("ShadowTypography");

    public static TextMeshProUGUI Label(
        RectTransform rect, UiTextRole role, float size, Color color,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        Apply(text, role, size, color, alignment);
        return text;
    }

    public static void Apply(TextMeshProUGUI text, UiTextRole role, float size, Color color,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        var styles = Active;
        bool heading = role == UiTextRole.Title;
        text.font = heading ? styles.title : role == UiTextRole.Number ? styles.number : styles.body;
        text.fontSharedMaterial = text.font.material;
        text.fontSize = size;
        text.fontStyle = FontStyles.Normal;
        text.alignment = alignment;
        text.characterSpacing = 0;
        text.lineSpacing = 0;
        // m5x7's native 16-point em draws seven-pixel capitals.
        // Titles use exactly 2x that bitmap; never shrink or fractionally scale it.
        text.fontSize = heading && size >= 12 ? 32 : 16;
        text.enableAutoSizing = false;
        text.fontFeatures.Clear();
        text.fontWeight = FontWeight.Regular;
        text.textPreprocessor = new PixelLineSpacing(text, styles.vietnameseLineSpacing);
        text.textWrappingMode = TMPro.TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Truncate;
        text.color = color;
        text.raycastTarget = false;
        text.richText = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void BindAuthoredLabels()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= ApplyAuthoredLabels;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += ApplyAuthoredLabels;
    }

    private static void ApplyAuthoredLabels(UnityEngine.SceneManagement.Scene scene,
        UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        // Includes the original world engravings without rewriting scene IDs.
        foreach (var root in scene.GetRootGameObjects())
        foreach (var label in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            if (label.font != Active.body && label.font != Active.title && label.font != Active.number)
                Apply(label, UiTextRole.Interface, 8, label.color, label.alignment);
    }

    // Tiny5's stacked Vietnamese marks extend beyond its Latin line metrics.
    // Reserve vertical room only when those marks occur; never alter the copy.
    private sealed class PixelLineSpacing : ITextPreprocessor
    {
        private readonly TMP_Text label;
        private readonly float extra;
        public PixelLineSpacing(TMP_Text label, float extra) { this.label = label; this.extra = extra; }

        public string PreprocessText(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            bool accented = false;
            foreach (char c in value)
                if ((c >= '\u1EA0' && c <= '\u1EF9') || (c >= '\u0300' && c <= '\u036F'))
                { accented = true; break; }
            // TMP expresses spacing as a percentage of the current em.
            label.lineSpacing = accented ? extra * 100 / 16 : 0;
            return value;
        }
    }
}
