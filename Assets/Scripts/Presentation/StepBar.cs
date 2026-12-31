using System.Collections.Generic;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>Shows the pages of the menu that follow each other, and which one is on the screen.</summary>
    sealed class StepBar
    {
        const int MostSteps = 4;

        readonly VisualElement bar;
        readonly List<Label> steps = new List<Label>();

        public StepBar(VisualElement bar)
        {
            this.bar = bar;
            for (var i = 0; i < MostSteps; i++)
            {
                steps.Add(Add(bar, new Label(), "step"));
                steps[i].AddToClassList("plate");
            }
        }

        /// <param name="names">In their order. Empty for a page that is not one of them.</param>
        /// <param name="here">Which one is on the screen, counted from 0.</param>
        public void Display(IReadOnlyList<string> names, int here)
        {
            Show(bar, names.Count > 0);
            for (var i = 0; i < steps.Count; i++)
            {
                Show(steps[i], i < names.Count ? $"{i + 1} {names[i]}" : "");
                steps[i].EnableInClassList("here", i == here);
            }
        }
    }
}
