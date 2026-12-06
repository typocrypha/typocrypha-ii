using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class BadgeSelectorMenu : MonoBehaviour
{
    [SerializeField] private MenuButton[] buttons;
    [SerializeField] private TextMeshProUGUI slotNameText;
    [SerializeField] private TextMeshProUGUI descriptionText;
    [SerializeField] private TextMeshProUGUI badgeNameText;
    [SerializeField] private UnityEvent onClose;
    [SerializeField] private RectTransform purchaseContainerRT;
    [SerializeField] private float purchaseContainerOffsetY = -470f;
    [SerializeField] private Image badgeIcon;

    private readonly List<BadgeWord> unlockedBadges = new List<BadgeWord>();
    private int selectedBadgeIndex;
    private int selectedButtonIndex;
    private int numActiveButtons;
    private BadgeWord.EquipmentSlot targetSlot;
    public bool IsShowing { get; private set; } = false;

    [Conditional("DEBUG"), ContextMenu("Upgrade Selected Badge")]
    private void UpgradeSelectedBadge()
    {
        if(selectedBadgeIndex >= 0 && unlockedBadges[selectedBadgeIndex].HasUpgrade)
        {
            unlockedBadges[selectedBadgeIndex].Upgrade();
            UpdateDescription();
            SetButtonText(buttons[selectedButtonIndex], selectedBadgeIndex);
        }
    }

    public void Open(BadgeWord.EquipmentSlot slot)
    {
        IsShowing = true;
        targetSlot = slot;
        gameObject.SetActive(true);
        unlockedBadges.Clear();
        foreach(var kvp in PlayerDataManager.Equipment.UnlockedBadgeWords)
        {
            if (kvp.Value.Slot != slot)
                continue;
            unlockedBadges.Add(kvp.Value);
        }
        unlockedBadges.Sort(WordComparer);

        int firstBadgeIndex = -1;
        if (!PlayerDataManager.Equipment.EquippedBadgeWords.ContainsKey(slot))
        {
            selectedBadgeIndex = -1;
            selectedButtonIndex = 0;
        }
        else
        {
            var equippedBadge = PlayerDataManager.Equipment.EquippedBadgeWords[slot];
            for (int i = 0; i < unlockedBadges.Count; i++)
            {
                if(equippedBadge == unlockedBadges[i])
                {
                    selectedBadgeIndex = i;
                    if (buttons.Length > selectedBadgeIndex + 1 || buttons.Length > unlockedBadges.Count)
                    {
                        selectedButtonIndex = selectedBadgeIndex + 1;
                    }
                    else if(unlockedBadges.Count - selectedBadgeIndex < buttons.Length)
                    {
                        selectedButtonIndex = buttons.Length - (unlockedBadges.Count - selectedBadgeIndex);
                        firstBadgeIndex = unlockedBadges.Count - buttons.Length;
                    }
                    else
                    {
                        selectedButtonIndex = buttons.Length / 2;
                        firstBadgeIndex = selectedBadgeIndex - selectedButtonIndex;
                    }
                    break;
                }
            }
        }
        numActiveButtons = -1;
        for (int i = 0; i < buttons.Length; ++i)
        {
            int badgeIndex = firstBadgeIndex + i;
            if(badgeIndex < unlockedBadges.Count)
            {
                SetButtonText(buttons[i], badgeIndex);
                buttons[i].gameObject.SetActive(true);
            }
            else
            {
                if(numActiveButtons == -1)
                {
                    numActiveButtons = i;
                }
                buttons[i].gameObject.SetActive(false);
            }
        }
        if(numActiveButtons == -1)
        {
            numActiveButtons = buttons.Length;
        }
        buttons[selectedButtonIndex].InitializeSelection();
        UpdateDescription();

        slotNameText.text = slot.ToString();
    }

    public void Close()
    {
        IsShowing = false;
        if(selectedBadgeIndex < 0)
        {
            PlayerDataManager.Equipment.UnequipBadgeLive(targetSlot, Battlefield.instance.Player);
        }
        else
        {
            PlayerDataManager.Equipment.EquipBadgeLive(unlockedBadges[selectedBadgeIndex], Battlefield.instance.Player);
        }
        buttons[selectedButtonIndex].OnDeselect(null);
        gameObject.SetActive(false);
        onClose?.Invoke();
    }

    public void CloseNoEquip()
    {
        IsShowing = false;
        buttons[selectedButtonIndex].OnDeselect(null);
        gameObject.SetActive(false);
        onClose?.Invoke();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.UpArrow))
        {
            if(selectedButtonIndex > 0)
            {
                buttons[--selectedButtonIndex].Select();
                selectedBadgeIndex--;
                UpdateDescription();
            }
            else if(selectedBadgeIndex > -1)
            {
                selectedBadgeIndex--;
                ScrollUp();
                UpdateDescription();
            }
        }
        else if (Input.GetKeyDown(KeyCode.DownArrow))
        {
            if (selectedButtonIndex < buttons.Length - 1 && selectedButtonIndex < numActiveButtons - 1)
            {
                buttons[++selectedButtonIndex].Select();
                selectedBadgeIndex++;
                UpdateDescription();
            }
            else if(selectedBadgeIndex < unlockedBadges.Count - 1)
            {
                selectedBadgeIndex++;
                ScrollDown();
                UpdateDescription();
            }
        }
    }

    private void UpdateDescription()
    {
        badgeIcon.gameObject.SetActive(selectedBadgeIndex >= 0 && unlockedBadges[selectedBadgeIndex].Icon != null);
        if (selectedBadgeIndex >= 0) badgeIcon.sprite = unlockedBadges[selectedBadgeIndex].Icon;
        descriptionText.text = selectedBadgeIndex < 0 ? string.Empty : unlockedBadges[selectedBadgeIndex].Description;
        badgeNameText.text = selectedBadgeIndex < 0 ? string.Empty : unlockedBadges[selectedBadgeIndex].DisplayName;
    }

    private void SetButtonText(MenuButton button, int badgeIndex)
    {
        button.SetText(badgeIndex < 0 ? EquipmentMenu.noBadgeText : unlockedBadges[badgeIndex].DisplayName);
    }

    private void ScrollUp()
    {
        for (int i = 0; i < buttons.Length; ++i)
        {
            int badgeIndex = selectedBadgeIndex + i;
            SetButtonText(buttons[i], badgeIndex);
            buttons[i].onSelect.RemoveAllListeners();
            buttons[i].onSelect.AddListener(() => ScrollToButton(buttons[i].transform as RectTransform));
        }
        buttons[0].OnSelect(null);
    }

    private void ScrollDown()
    {
        for (int i = 0; i < buttons.Length; ++i)
        {
            int badgeIndex = selectedBadgeIndex - i;
            SetButtonText(buttons[(buttons.Length - 1) - i], badgeIndex);
        }
        buttons[buttons.Length - 1].OnSelect(null);
    }

    private void ScrollToButton(RectTransform buttonRect, bool immediate = false)
    {
        var newAnchorY = purchaseContainerOffsetY - 0.5f * buttonRect.rect.height - buttonRect.anchoredPosition.y;

        DOTween.Kill("ScrollBadgeSelection");
        purchaseContainerRT.DOAnchorPosY(newAnchorY, 0.1f).SetId("ScrollBadgeSelection");
        if (immediate) DOTween.Complete("ScrollBadgeSelection");
    }


    private static int WordComparer(BadgeWord w1, BadgeWord w2)
    {
        return w1.Key.CompareTo(w2.Key);
    }
}
