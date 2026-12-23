using UnityEngine;
using UnityEngine.UIElements;

namespace Ui
{
    // Profil radar grafiği: her eksen 0..1; değerler yazıyla da gösterilir
    public class RadarChart : VisualElement
    {
        const float Width = 700, Height = 460, Radius = 160;
        readonly float[] _values;

        public RadarChart(string[] names, float[] values)
        {
            _values = values;
            AddToClassList("radar");
            style.width = Width;
            style.height = Height;

            for (int i = 0; i < values.Length; i++)
            {
                var label = new Label($"{names[i]}\n{Mathf.RoundToInt(values[i] * 100)}%") { pickingMode = PickingMode.Ignore };
                label.AddToClassList("radar__label");
                var p = Point(i, values.Length, 1.3f);
                label.style.left = p.x - 110;
                label.style.top = p.y - 30;
                Add(label);
            }

            generateVisualContent += Draw;
        }

        // Eksen 0 tepede, saat yönünde; value=1 dış halka
        public static Vector2 Point(int axis, int axisCount, float value)
        {
            float angle = (axis * 360f / axisCount - 90f) * Mathf.Deg2Rad;
            return new Vector2(Width / 2, Height / 2) + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (Radius * value);
        }

        void Draw(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            int n = _values.Length;

            painter.lineWidth = 2;
            painter.strokeColor = new Color32(200, 197, 190, 255);
            for (int ring = 1; ring <= 4; ring++)
            {
                Polygon(painter, n, _ => ring / 4f);
                painter.Stroke();
            }

            for (int i = 0; i < n; i++)
            {
                painter.BeginPath();
                painter.MoveTo(Point(i, n, 0));
                painter.LineTo(Point(i, n, 1));
                painter.Stroke();
            }

            painter.lineWidth = 4;
            painter.strokeColor = new Color32(40, 38, 35, 255);
            painter.fillColor = new Color32(130, 160, 130, 110);
            Polygon(painter, n, i => _values[i]);
            painter.Fill();
            painter.Stroke();
        }

        static void Polygon(Painter2D painter, int n, System.Func<int, float> value)
        {
            painter.BeginPath();
            painter.MoveTo(Point(0, n, value(0)));
            for (int i = 1; i < n; i++) painter.LineTo(Point(i, n, value(i)));
            painter.ClosePath();
        }
    }
}
