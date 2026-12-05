using UnityEngine;
using UnityEngine.EventSystems;

public sealed class AriJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler,
    IPointerUpHandler, IInitializePotentialDragHandler
{
    private RectTransform baseRect;
    private RectTransform thumb;
    private float travel;
    private int? pointerId;

    public Vector2 Direction { get; private set; }

    public void Initialize(RectTransform thumbRect, float thumbTravel)
    {
        baseRect = (RectTransform)transform;
        thumb = thumbRect;
        travel = thumbTravel;
    }

    public void OnInitializePotentialDrag(PointerEventData eventData)
    {
        eventData.useDragThreshold = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (pointerId.HasValue || eventData.button != PointerEventData.InputButton.Left)
            return;

        pointerId = eventData.pointerId;
        OnDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId != pointerId)
            return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                baseRect, eventData.position, eventData.pressEventCamera, out Vector2 position))
        {
            Direction = Vector2.ClampMagnitude(position / travel, 1f);
            thumb.anchoredPosition = Direction * travel;
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId == pointerId)
            Release();
    }

    public void Release()
    {
        pointerId = null;
        Direction = Vector2.zero;
        if (thumb)
            thumb.anchoredPosition = Vector2.zero;
    }

    private void OnDisable() => Release();
}
