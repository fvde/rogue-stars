using RogueStars.Rules.Core;
using TMPro;
using UnityEngine;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// THE out-of-run skill (owner 2026-12-02: one shared component for parts, blueprints, aliens, heroes and mounts): a card with the
    /// skill's title, an optional tag (the step or "AT S"), its text with the numbers level-ups change coloured (the numbers that differ
    /// from <c>compare</c>, the same text at the next level / star / step: <see cref="SkillText.MarkChanged"/>); dim when not active.
    /// In runs the run's skill tiles are used instead.
    /// </summary>
    public static class SkillBlock
    {
        public static readonly Color LevelColor = Theme.Hex(0xFFD54A);

        public static RectTransform Build(Transform parent, string title, string text, string compare = null, bool active = true, string tag = null, string name = "Skill")
        {
            var card = Ui.Card(parent, active ? Theme.Hex(0x2B2847) : Theme.Hex(0x302C45), active ? Theme.Hex(0x6A4FD0) : Theme.Hex(0x45405E), 20, 16, 4, 3, name);
            var top = Ui.Row(card, 40, 8, null, 0, "SkillTop");
            var name0 = Kit.Title(top, title ?? "", 28, active ? Color.white : Theme.Hex(0x8C86A8), TextAnchor.MiddleLeft, "SkillName");
            Ui.Size(name0, -1, -1, 1);
            name0.enableAutoSizing = true; name0.fontSizeMin = 18; name0.fontSizeMax = 28; // a long title shrinks inside the card
            if (!string.IsNullOrEmpty(tag)) Ui.Chip(top, tag.ToUpperInvariant(), Theme.Hex(0x5B5578), Color.white, 20, 36, null, "SkillTag");
            var body = Ui.Label(card, Colour(SkillText.MarkChanged(text ?? "", compare), active), 23, active ? Theme.Hex(0xE8E4F8) : Theme.Hex(0x8C86A8), TextAnchor.MiddleLeft, "SkillText");
            body.richText = true;
            body.textWrappingMode = TextWrappingModes.Normal;
            return card;
        }

        /// <summary>The level marks as colour tags (and cost marks as plain text).</summary>
        public static string Colour(string marked, bool active)
        {
            if (string.IsNullOrEmpty(marked)) return "";
            string hex = ColorUtility.ToHtmlStringRGB(active ? LevelColor : Color.Lerp(LevelColor, Color.gray, 0.5f));
            return SkillText.StripMarks(marked).Replace(SkillText.LevelStart.ToString(), "<b><color=#" + hex + ">").Replace(SkillText.LevelEnd.ToString(), "</color></b>");
        }
    }
}
