using UnityEngine;
using UnityEngine.UI;

namespace Shift.F06
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class F06SocketOutline : MaskableGraphic
    {
        internal F06SocketType Shape;
        internal Color Edge = new Color32(87, 112, 109, 255);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            DrawShape(mesh, rectTransform.rect, Edge);
            var inset = rectTransform.rect;
            inset.min += new Vector2(2f, 2f);
            inset.max -= new Vector2(2f, 2f);
            DrawShape(mesh, inset, color);
        }

        private void DrawShape(VertexHelper mesh, Rect box, Color fill)
        {
            float cut = Shape == F06SocketType.Boolean ? 18f : Shape == F06SocketType.Value ? 12f : 5f;
            float middle = Shape == F06SocketType.Boolean ? box.center.y : box.center.y + box.height * 0.23f;
            int start = mesh.currentVertCount;
            mesh.AddVert(new Vector2(box.xMin + cut, box.yMax), fill, Vector2.zero);
            mesh.AddVert(new Vector2(box.xMax - cut, box.yMax), fill, Vector2.zero);
            mesh.AddVert(new Vector2(box.xMax, middle), fill, Vector2.zero);
            mesh.AddVert(new Vector2(box.xMax, box.center.y * 2f - middle), fill, Vector2.zero);
            mesh.AddVert(new Vector2(box.xMax - cut, box.yMin), fill, Vector2.zero);
            mesh.AddVert(new Vector2(box.xMin + cut, box.yMin), fill, Vector2.zero);
            mesh.AddVert(new Vector2(box.xMin, box.center.y * 2f - middle), fill, Vector2.zero);
            mesh.AddVert(new Vector2(box.xMin, middle), fill, Vector2.zero);
            for (int i = 1; i < 7; i++) mesh.AddTriangle(start, start + i, start + i + 1);
        }
    }
}
