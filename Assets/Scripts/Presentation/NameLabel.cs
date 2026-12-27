using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows a name in letters that get smaller if there is no room for them. The style says how large they are at most and
    /// at least.
    /// </summary>
    sealed class NameLabel : Label
    {
        static readonly CustomStyleProperty<float> LargestId = new CustomStyleProperty<float>("--largest-letters");
        static readonly CustomStyleProperty<float> SmallestId = new CustomStyleProperty<float>("--smallest-letters");

        readonly Func<float> room;
        float largest;
        float smallest;

        /// <param name="room">How wide the text can be, in pixels. As wide as the label if nothing is given.</param>
        public NameLabel(Func<float> room = null)
        {
            this.room = room ?? (() => contentRect.width);
            RegisterCallback<CustomStyleResolvedEvent>(resolved =>
            {
                resolved.customStyle.TryGetValue(LargestId, out largest);
                resolved.customStyle.TryGetValue(SmallestId, out smallest);
                Fit();
            });
            RegisterCallback<GeometryChangedEvent>(_ => Fit());
            RegisterCallback<ChangeEvent<string>>(_ => Fit());
        }

        void Fit()
        {
            var now = resolvedStyle.fontSize;
            var width = room();
            if (largest <= 0f || now <= 0f || float.IsNaN(width) || width <= 0f) return;
            var needed = MeasureTextSize(text, 0f, MeasureMode.Undefined, 0f, MeasureMode.Undefined).x * largest / now;
            // Whole pixels, so that it comes to rest.
            var fitting = needed <= width ? largest : Mathf.Clamp(Mathf.Floor(largest * width / needed), smallest, largest);
            if (!Mathf.Approximately(fitting, now)) style.fontSize = fitting;
        }
    }
}
