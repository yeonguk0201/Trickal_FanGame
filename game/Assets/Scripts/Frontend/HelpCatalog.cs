using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    // Help-0: an orange box around part of the screenshot with a line to a short label, like a hand-drawn note.
    [Serializable]
    public sealed class HelpCallout
    {
        [SerializeField] private string label;
        // The marked part of the screenshot: fractions of the picture, from its top-left corner.
        [SerializeField] private Rect area;
        // Centre of the label: fractions of the screenshot frame, from its top-left corner.
        [SerializeField] private Vector2 labelPosition;
        // Off for a sheet of separate artworks, where the label alone names the piece above it.
        [SerializeField] private bool outline = true;

        public HelpCallout(string label, Rect area, Vector2 labelPosition, bool outline = true)
        {
            this.label = label;
            this.area = area;
            this.labelPosition = labelPosition;
            this.outline = outline;
        }

        public string Label => label;
        public Rect Area => area;
        public Vector2 LabelPosition => labelPosition;
        public bool Outline => outline;
    }

    // Help-0 (docs/42): one help tab. The ID is a stable key (help-<topic>); the screenshot is a capture of the real
    // game screen or a sheet of artworks, and an empty one shows a placeholder. A text-only topic has no picture.
    [Serializable]
    public sealed class HelpTopic
    {
        [SerializeField] private string id;
        [SerializeField] private string tabLabel;
        [SerializeField] private string title;
        [SerializeField, TextArea(4, 14)] private string body;
        [SerializeField] private Sprite screenshot;
        [SerializeField] private bool textOnly;
        // Where the screenshot sits in the frame (fractions, top-left origin); it keeps its aspect inside this area,
        // and the rest of the frame is room for the callout labels.
        [SerializeField] private Rect pictureArea = new(0f, 0f, 1f, 1f);
        [SerializeField] private List<HelpCallout> callouts = new();

        public HelpTopic(string id, string tabLabel, string title, string body)
        {
            this.id = id;
            this.tabLabel = tabLabel;
            this.title = title;
            this.body = body;
        }

        // For the default topics: no picture at all; the description takes the whole pane.
        public HelpTopic TextOnly()
        {
            textOnly = true;
            return this;
        }

        // Setup: a topic saved before it had picture settings takes them from the default topic. A topic that already
        // has callouts, or is text-only, keeps its own.
        public bool AdoptPictureSettings(HelpTopic defaults)
        {
            if (defaults == null || textOnly || (callouts != null && callouts.Count > 0)) return false;
            if (!defaults.textOnly && defaults.callouts.Count == 0) return false;
            textOnly = defaults.textOnly;
            pictureArea = defaults.pictureArea;
            callouts = new List<HelpCallout>(defaults.callouts);
            return true;
        }

        public HelpTopic WithPicture(Rect area, params HelpCallout[] notes)
        {
            pictureArea = area;
            callouts = new List<HelpCallout>(notes ?? Array.Empty<HelpCallout>());
            return this;
        }

        public string Id => id;
        public string TabLabel => tabLabel;
        public string Title => title;
        public string Body => body;
        // What the help screen shows: the description with the live key table in place of ControlsToken.
        public string DisplayBody => (body ?? string.Empty).Replace(HelpCatalog.ControlsToken, GameControls.ListText());
        public Sprite Screenshot
        {
            get => screenshot;
            set => screenshot = value;
        }
        public bool IsTextOnly => textOnly;
        public Rect PictureArea => pictureArea.width > 0f && pictureArea.height > 0f ? pictureArea : new Rect(0f, 0f, 1f, 1f);
        public IReadOnlyList<HelpCallout> Callouts => callouts;
    }

    // Help-0: the tabs of the home 도움말 screen, top to bottom. Adding a tab is adding an entry here; Help-0 setup
    // only adds the default topics that are missing and never rewrites text edited in the asset.
    [CreateAssetMenu(fileName = "help-catalog", menuName = "Trickal Fan Game/Help Catalog")]
    public sealed class HelpCatalog : ScriptableObject
    {
        // Put in a description to show the play keys from GameControls, so a changed key needs no text edit.
        public const string ControlsToken = "{controls}";

        [SerializeField] private List<HelpTopic> topics = new();

        public IReadOnlyList<HelpTopic> Topics => topics;

        public HelpTopic Find(string id) => topics.Find(topic => topic != null && topic.Id == id);

        public void Add(HelpTopic topic) => topics.Add(topic);
    }
}
