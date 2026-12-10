using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>One focus callback per button, shared by mouse hover and keyboard selection.</summary>
public sealed class PixelMenuFocus : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler
{
    private Button button;
    private Action<Button> selected;
    private Color keyboardColor;
    public void Initialize(Button owner, Action<Button> onSelected)
    { button = owner; selected = onSelected; keyboardColor = owner.colors.selectedColor; }
    public void OnPointerEnter(PointerEventData data)
    {
        if (button != null && button.IsInteractable() && EventSystem.current != null)
        {
            var colors = button.colors;
            colors.selectedColor = colors.highlightedColor;
            button.colors = colors;
            EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }
    public void OnPointerExit(PointerEventData data)
    {
        if (button == null) return;
        var colors = button.colors; colors.selectedColor = keyboardColor; button.colors = colors;
    }
    public void OnSelect(BaseEventData data) { if (button != null && button.IsInteractable()) selected?.Invoke(button); }
}
