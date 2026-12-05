using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class RoomCameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private SpriteRenderer map;
    [SerializeField] private Vector2 targetOffset;
    [SerializeField, Min(0.1f)] private float orthographicSize = 3.35f;
    // The visible part of the map, in normalized sprite coordinates.
    [SerializeField] private Rect mapContent = new Rect(0f, 0f, 1f, 1f);

    private Camera followCamera;

    private void Awake()
    {
        followCamera = GetComponent<Camera>();
    }

    private void LateUpdate()
    {
        if (!target || !map)
            return;

        Bounds spriteBounds = map.bounds;
        Vector2 visibleSize = Vector2.Scale(spriteBounds.size, mapContent.size);
        Vector2 visibleCenter = (Vector2)spriteBounds.min +
            Vector2.Scale(spriteBounds.size, mapContent.center);

        float aspect = followCamera.aspect;
        float sizeLimit = Mathf.Min(visibleSize.y * 0.5f, visibleSize.x * 0.5f / aspect);
        float halfHeight = Mathf.Min(orthographicSize, sizeLimit);
        float halfWidth = halfHeight * aspect;
        followCamera.orthographicSize = halfHeight;

        Vector2 travel = Vector2.Max(Vector2.zero,
            visibleSize * 0.5f - new Vector2(halfWidth, halfHeight));
        Vector2 focus = (Vector2)target.position + targetOffset;
        Vector2 offset = focus - visibleCenter;
        transform.position = new Vector3(
            visibleCenter.x + Mathf.Clamp(offset.x, -travel.x, travel.x),
            visibleCenter.y + Mathf.Clamp(offset.y, -travel.y, travel.y),
            transform.position.z);
    }
}
