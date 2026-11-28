
using UnityEngine;

public class TargetIndicator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private RectTransform canvasRect;

    [Header("UI Markers")]
    [SerializeField] private RectTransform screenMarker;
    [SerializeField] private RectTransform edgeMarker;

    [Header("Settings")]
    [SerializeField] private float hideDistance = 10f;
    [SerializeField] private float edgePadding = 50f;
    [SerializeField] private bool rotateEdgeMarker = true;

    [Header("Smoothing")]
    [SerializeField] private float movementSmoothTime = 0.12f;
    [SerializeField] private float rotationSmoothTime = 0.12f;

    private Vector2 screenVelocity;
    private Vector2 edgeVelocity;
    private float rotationVelocity;

    private bool wasScreenVisible;
    private bool wasEdgeVisible;

    private void LateUpdate()
    {
        if (playerCamera == null || canvasRect == null || screenMarker == null || edgeMarker == null)
        {
            SetMarkers(false, false);
            return;
        }

        float distance = Vector3.Distance(
            playerCamera.transform.position,
            transform.position
        );

        if (distance <= hideDistance)
        {
            SetMarkers(false, false);
            return;
        }

        Vector3 screenPoint = playerCamera.WorldToScreenPoint(
            transform.position
        );

        Vector3 viewportPoint = playerCamera.WorldToViewportPoint(
            transform.position
        );

        bool isInFront = screenPoint.z > 0;

        bool isVisible =
            isInFront &&
            viewportPoint.x >= 0f &&
            viewportPoint.x <= 1f &&
            viewportPoint.y >= 0f &&
            viewportPoint.y <= 1f;

        if (isVisible)
        {
            ShowScreenMarker(screenPoint);
        }
        else
        {
            ShowEdgeMarker(viewportPoint, isInFront);
        }
    }

    private void ShowScreenMarker(Vector3 screenPoint)
    {
        bool entering = !wasScreenVisible;
        SetMarkers(true, false);

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            screenPoint,
            null,
            out Vector2 targetPosition
        );

        if (entering)
        {
            screenMarker.anchoredPosition = targetPosition;
            screenVelocity = Vector2.zero;
        }
        else
        {
            screenMarker.anchoredPosition = Vector2.SmoothDamp(
                screenMarker.anchoredPosition,
                targetPosition,
                ref screenVelocity,
                movementSmoothTime
            );
        }
    }

    private void ShowEdgeMarker(Vector3 viewportPoint, bool isInFront)
    {
        bool entering = !wasEdgeVisible;
        SetMarkers(false, true);

        Vector2 direction = new Vector2(
            viewportPoint.x - 0.5f,
            viewportPoint.y - 0.5f
        );

        if (!isInFront)
            direction = -direction;

        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector2.up;

        direction.Normalize();

        Rect rect = canvasRect.rect;

        float halfWidth = Mathf.Max(0f, rect.width * 0.5f - edgePadding);
        float halfHeight = Mathf.Max(0f, rect.height * 0.5f - edgePadding);
        float scaleX = direction.x == 0f ? float.PositiveInfinity : halfWidth / Mathf.Abs(direction.x);
        float scaleY = direction.y == 0f ? float.PositiveInfinity : halfHeight / Mathf.Abs(direction.y);

        float scale = Mathf.Min(scaleX, scaleY);

        Vector2 targetPosition = direction * scale;

        if (entering)
        {
            edgeMarker.anchoredPosition = targetPosition;
            edgeVelocity = Vector2.zero;
        }
        else
        {
            edgeMarker.anchoredPosition = Vector2.SmoothDamp(
                edgeMarker.anchoredPosition,
                targetPosition,
                ref edgeVelocity,
                movementSmoothTime
            );
        }

        if (rotateEdgeMarker)
        {
            float targetAngle = Mathf.Atan2(
                direction.y,
                direction.x
            ) * Mathf.Rad2Deg - 90f;

            float smoothAngle = entering ? targetAngle : Mathf.SmoothDampAngle(
                edgeMarker.localEulerAngles.z, targetAngle, ref rotationVelocity, rotationSmoothTime);

            edgeMarker.localRotation = Quaternion.Euler(
                0f, 0f, smoothAngle
            );
        }
    }

    private void OnDisable() => SetMarkers(false, false);

    private void SetMarkers(bool screen, bool edge)
    {
        if (screenMarker != null && screenMarker.gameObject.activeSelf != screen)
            screenMarker.gameObject.SetActive(screen);
        if (edgeMarker != null && edgeMarker.gameObject.activeSelf != edge)
            edgeMarker.gameObject.SetActive(edge);
        if (edge && !wasEdgeVisible)
            rotationVelocity = 0f;
        wasScreenVisible = screen;
        wasEdgeVisible = edge;
    }
}
