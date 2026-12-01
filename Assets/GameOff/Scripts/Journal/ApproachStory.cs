using System.Collections.Generic;
using GameOff.Maps;
using UnityEngine;

namespace SHIFT.Journal
{
    public sealed class ApproachStory
    {
        public string Id { get; }
        public string Chapter { get; }
        public string Title { get; }
        public string Text { get; }
        public ApproachStory(string title, string text, string chapter = null, string id = null)
        {
            Id = id;
            Chapter = chapter;
            Title = title;
            Text = text;
        }

        internal static string InstanceId(MonoBehaviour target, bool distinguishPlacementChildren = false)
        {
            var placement = target.GetComponentInParent<FacilityPlacement>();
            bool hasPlacement = placement != null && placement.Layout != null && !string.IsNullOrEmpty(placement.PlacementId);
            if (hasPlacement && !distinguishPlacementChildren)
                return target.gameObject.scene.path + "/" + placement.Layout.roomId + "/" + placement.PlacementId + "/" + target.GetType().Name;

            var root = hasPlacement ? placement.transform : null;
            var hierarchy = new Stack<string>();
            for (var node = target.transform; node != null && node != root; node = node.parent)
            {
                int namesakes = 0;
                if (node.parent != null)
                    for (int i = 0; i < node.GetSiblingIndex(); i++)
                        if (node.parent.GetChild(i).name == node.name) namesakes++;
                hierarchy.Push($"{node.name.Length}:{node.name}#{namesakes}");
            }
            string prefix = target.gameObject.scene.path;
            if (hasPlacement) prefix += "/" + placement.Layout.roomId + "/" + placement.PlacementId;
            return prefix + "/" + string.Join("/", hierarchy) + "/" + target.GetType().Name;
        }
    }
}
