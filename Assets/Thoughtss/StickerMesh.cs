using UnityEngine;
using UnityEngine.UI;

namespace Thoughtss
{
    internal sealed class StickerMesh : BaseMeshEffect
    {
        private RectTransform source;
        private RectTransform preview;
        private StickerQuad quad;

        public void SetProjection(RectTransform source, RectTransform preview, StickerQuad quad)
        {
            this.source = source;
            this.preview = preview;
            this.quad = quad;
            graphic.SetVerticesDirty();
        }

        public void ClearProjection()
        {
            preview = null;
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vertices)
        {
            if (preview == null)
                return;

            var item = default(UIVertex);
            RectTransform target = graphic.rectTransform;
            Matrix4x4 toSource = source.worldToLocalMatrix * target.localToWorldMatrix;
            Matrix4x4 fromPreview = target.worldToLocalMatrix * preview.localToWorldMatrix;
            Rect bounds = source.rect;
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref item, i);
                Vector3 local = toSource.MultiplyPoint3x4(item.position);
                Vector2 projected = quad.Point((local.x - bounds.xMin) / bounds.width,
                    (local.y - bounds.yMin) / bounds.height);
                item.position = fromPreview.MultiplyPoint3x4(projected);
                vertices.SetUIVertex(item, i);
            }
        }
    }
}
