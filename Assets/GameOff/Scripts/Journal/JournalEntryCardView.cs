using GameOff;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SHIFT.Journal
{
    /// <summary>
    /// 笔记卡片：把一条 JournalEntryData 绑定到图片、标题、正文与来源标签。
    /// 卡片 prefab 由 JournalUIController 在运行时按数据实例化。
    /// </summary>
    public sealed class JournalEntryCardView : MonoBehaviour
    {
        [SerializeField] private Image entryImage;
        [SerializeField] private TMP_Text entryTitle;
        [SerializeField] private TMP_Text entryBody;
        [SerializeField] private TMP_Text sourceLabel;

        [Tooltip("缺少图片时显示的占位底色。")]
        [SerializeField] private Color emptyImageColor = new Color(0.19f, 0.27f, 0.28f, 1f);

        private void Awake()
        {
            if (entryTitle == null) return;
            entryTitle.fontSizeMax = entryTitle.fontSize;
            entryTitle.fontSizeMin = entryTitle.fontSize * .68f;
            entryTitle.enableAutoSizing = true;
            entryTitle.enableWordWrapping = false;
            entryTitle.overflowMode = TextOverflowModes.Ellipsis;
        }

        public void Bind(JournalEntryData data)
        {
            if (data == null) return;
            if (entryImage != null)
            {
                entryImage.sprite = data.image;
                entryImage.color = data.image != null ? Color.white : emptyImageColor;
            }
            if (entryTitle != null) ShiftLanguage.Set(entryTitle, data.title);
            if (entryBody != null)
            {
                if (data.entryId != null && data.entryId.StartsWith("APPROACH/", System.StringComparison.Ordinal))
                {
                    entryBody.fontSizeMax = entryBody.fontSize;
                    entryBody.fontSizeMin = entryBody.fontSize * .52f;
                    entryBody.enableAutoSizing = true;
                }
                ShiftLanguage.Set(entryBody, data.body);
            }
            if (sourceLabel != null) ShiftLanguage.Set(sourceLabel, data.sourceLabel);
        }
    }
}
