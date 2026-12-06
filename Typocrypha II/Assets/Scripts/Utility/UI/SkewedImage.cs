using UnityEngine;
using UnityEngine.UI;

public class SkewedImage : Image
{
	[SerializeField] private Vector3 bottomLeftOffset;
	[SerializeField] private Vector3 topLeftOffset;
	[SerializeField] private Vector3 bottomRightOffset;
	[SerializeField] private Vector3 topRightOffset;

	protected override void OnPopulateMesh(VertexHelper vh)
	{
		var color32 = (Color32)color;

		float minX = (0f - rectTransform.pivot.x) * rectTransform.rect.width;
		float minY = (0f - rectTransform.pivot.y) * rectTransform.rect.height;
		float maxX = (1f - rectTransform.pivot.x) * rectTransform.rect.width;
		float maxY = (1f - rectTransform.pivot.y) * rectTransform.rect.height;

		vh.Clear();

		vh.AddVert(new Vector3(minX, minY) + bottomLeftOffset, color32, new Vector2(0, 0));
		vh.AddVert(new Vector3(minX, maxY) + topLeftOffset, color32, new Vector2(0, 1));
		vh.AddVert(new Vector3(maxX, maxY) + topRightOffset, color32, new Vector2(1, 1));
		vh.AddVert(new Vector3(maxX, minY) + bottomRightOffset, color32, new Vector2(1, 0));

		vh.AddTriangle(0, 1, 2);
		vh.AddTriangle(2, 3, 0);
	}
}
