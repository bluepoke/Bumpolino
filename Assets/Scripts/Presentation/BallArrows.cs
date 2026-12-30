using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>Points to the Ball from the edge of every view that does not show it, which happens in the Halves of the Split Screen.</summary>
    sealed class BallArrows
    {
        // Of the screen, from the middle of the arrow to the edges. At the top there are the displays of the Players and the Goals.
        const float RoomToEdge = 80f;
        const float RoomToTop = 210f;

        readonly VisualElement page;
        readonly List<VisualElement> arrows = new List<VisualElement>();

        public BallArrows(VisualElement page)
        {
            this.page = page;
            page.Clear();
        }

        /// <param name="ball">None to show no arrow at all.</param>
        public void Show(Ball ball, IReadOnlyList<PlayerView> views)
        {
            while (arrows.Count < views.Count) arrows.Add(Add(page, new VisualElement(), "ball-arrow"));
            for (var i = 0; i < arrows.Count; i++)
            {
                var isNeeded = ball && i < views.Count && views[i].Camera && !IsInPicture(ball, views[i].Camera);
                Elements.Show(arrows[i], isNeeded);
                if (isNeeded) Point(arrows[i], ball, views[i].Camera);
            }
        }

        /// <summary>Any part of it.</summary>
        static bool IsInPicture(Ball ball, Camera view)
        {
            var place = view.WorldToViewportPoint(ball.transform.position);
            var beside = view.WorldToViewportPoint(ball.transform.position + view.transform.right * ball.Radius);
            var above = view.WorldToViewportPoint(ball.transform.position + view.transform.up * ball.Radius);
            var (width, height) = (Mathf.Abs(beside.x - place.x), Mathf.Abs(above.y - place.y));
            return place.z > 0f && place.x > -width && place.x < 1f + width && place.y > -height && place.y < 1f + height;
        }

        void Point(VisualElement arrow, Ball ball, Camera view)
        {
            var screen = page.layout.size;
            if (float.IsNaN(screen.x)) return;
            var shown = OnScreen(screen, view);
            var room = Rect.MinMaxRect(shown.xMin + RoomToEdge, shown.yMin + RoomToTop, shown.xMax - RoomToEdge, shown.yMax - RoomToEdge);
            var place = view.WorldToViewportPoint(ball.transform.position);
            var way = OnScreen(screen, view, place) - room.center;
            // Behind the camera everything is the wrong way round.
            if (place.z < 0f) way = -way;
            var share = Mathf.Min(room.width / 2f / Mathf.Max(1f, Mathf.Abs(way.x)), room.height / 2f / Mathf.Max(1f, Mathf.Abs(way.y)));
            var middle = room.center + way * share;
            arrow.style.left = middle.x - arrow.layout.width / 2f;
            arrow.style.top = middle.y - arrow.layout.height / 2f;
            arrow.style.rotate = new Rotate(Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
        }
    }
}
