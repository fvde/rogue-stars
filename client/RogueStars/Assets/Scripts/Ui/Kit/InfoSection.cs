using System;
using UnityEngine;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// One section of an info tooltip (<see cref="KitV2.InfoTooltip"/>): a heading and text, or a shared panel (<see cref="Panel"/>:
    /// a stats sheet, a progression sheet, a skill block) built in its place (owner 2026-12-02: tooltips use the same panels).
    /// </summary>
    public sealed class InfoSection
    {
        public string Heading, Body;
        public Action<RectTransform> Panel;

        public InfoSection(string heading, string body) { Heading = heading; Body = body; }

        public static InfoSection Of(Action<RectTransform> panel) => new InfoSection(null, null) { Panel = panel };
    }
}
