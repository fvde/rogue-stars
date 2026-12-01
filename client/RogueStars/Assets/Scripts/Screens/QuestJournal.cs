using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// The Run Quests' story so far (the run's "Story so far" sheet; the Journal screen is gone, owner 2026-12-01): one line per
    /// chapter, oldest first.
    /// </summary>
    public static class QuestJournal
    {
        /// <summary>The journal lines of a chain, oldest first (the last <paramref name="last"/> only when above 0).</summary>
        public static void Entries(Transform parent, ContentDb c, GameState s, RunQuestDef q, int last)
        {
            var p = RunSystem.QuestProgressOf(s, q.Id);
            var list = p?.Journal ?? new List<QuestJournalEntry>();
            if (list.Count == 0) { Ui.Label(parent, "Nothing written yet.", Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleLeft, "JournalEmpty"); return; }
            int from = last > 0 ? Mathf.Max(0, list.Count - last) : 0;
            for (int i = from; i < list.Count; i++)
            {
                var e = list[i];
                var title = q.Node(e.NodeId)?.Title ?? e.NodeId;
                var row = Ui.Column(parent, 2, 0, null, "Entry:" + e.Chapter);
                Ui.Label(row, "Chapter " + e.Chapter + " · " + title, Theme.FontSmall, Theme.Gold, TextAnchor.MiddleLeft, "EntryTitle");
                var line = Ui.Label(row, e.Line, Theme.FontSmall, Theme.Text, TextAnchor.UpperLeft, "EntryLine");
                line.textWrappingMode = TextWrappingModes.Normal;
            }
        }
    }
}
