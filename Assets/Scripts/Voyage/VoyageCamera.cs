using UnityEngine;


public class VoyageCamera : MonoBehaviour
{
    public Transform target;
    public float followSpeed = 5f;
    public float minZoom = 3f;
    public float maxZoom = 65f;
    public float panSpeed = 14f;
    public bool edgeScrolling = true;
    [Range(0.03f, 0.2f)] public float edgeScrollZone = 0.08f;
    [Range(5f, 85f)] public float minPitchAboveHorizon = 10f;
    [Range(15f, 89f)] public float maxPitchAboveHorizon = 75f;
    public bool IsFree { get; private set; }
    public bool IsCameraDragging { get; private set; }
    public bool IsCameraRotating { get; private set; }
    public Vector3 FocusPoint => IsFree ? freeFocus : target != null ? target.position : Vector3.zero;
    private Vector3 offset, freeFocus;
    private Vector3 defaultFollowOffset;
    private Quaternion defaultFollowRotation;
    private Camera view;
    [SerializeField, Tooltip("Поза камеры над кораблём до начала плавания.")]
    private Transform sailingPose;
    private Pose menuPose;
    private bool menuOrthographic, showingMenu;
    private float menuSize;
    private Vector2 previousPointer;
    private bool pointerKnown;
    private bool hasFollowPose;
    [SerializeField] private HexWorldGenerator world;
    [SerializeField] private IslandSettlement settlement;
    [SerializeField] private IslandVoyage voyage;
    private Bounds? shoreBounds;
    private float? transitionZoom;
    [SerializeField, Min(1f), Tooltip("Масштаб вида с корабля в радиусах гекса.")]
    private float sailingHalfHeight = 9f;
    private float? sailingZoomLimit;
    private Quaternion sailingRotation;
    internal bool IsChangingScale => transitionZoom.HasValue;
    private const float ShoreFrameHalfWidthInHexRadii = 9.75f;
    [SerializeField, Min(2f), Tooltip("Ширина первого кадра берега в радиусах гекса.")]
    private float openingShoreHalfWidth = 6.25f;
    [SerializeField, Range(25f, 55f), Tooltip("Наклон камеры при первом взгляде на берег.")]
    private float openingShorePitch = 35f;
    private float shoreMinZoom, shoreHexSize;

    private float ShoreZoomLimit(Bounds bounds, Vector3 right, Vector3 up)
    {
        Vector3 half = bounds.extents;
        float width = Mathf.Abs(right.x) * half.x + Mathf.Abs(right.y) * half.y + Mathf.Abs(right.z) * half.z;
        float height = Mathf.Abs(up.x) * half.x + Mathf.Abs(up.y) * half.y + Mathf.Abs(up.z) * half.z;
        float padding = shoreHexSize * 1.35f;
        return Mathf.Max(shoreMinZoom, (width + padding) / Mathf.Max(.1f, view.aspect), height + padding);
    }
    private float? lastShoreZoom;

    public void FrameShore(Bounds bounds, Vector3 center, Vector3 inland, float hexSize, bool opening = false)
    {
        bool enteringShore = !shoreBounds.HasValue;
        shoreBounds = bounds;
        shoreMinZoom = 1.95f * hexSize;
        shoreHexSize = hexSize;
        view.orthographic = true;
        float halfWidth = opening ? openingShoreHalfWidth : ShoreFrameHalfWidthInHexRadii;
        float startZoom = halfWidth * hexSize / Mathf.Clamp(view.aspect, 1.35f, 2.4f);

        inland.y = 0;
        if (opening)
        {
            float pitch = openingShorePitch * Mathf.Deg2Rad;
            offset = (-inland.normalized * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch)) * (32f * hexSize);
        }
        else offset = (-inland.normalized * .67f + Vector3.up * .74f) * (32f * hexSize);
        FocusAt(center);
        if (enteringShore)
        {
            var rotation = Quaternion.LookRotation(-offset);
            ChangeScale(Mathf.Clamp(lastShoreZoom ?? startZoom, shoreMinZoom,
                ShoreZoomLimit(bounds, rotation * Vector3.right, rotation * Vector3.up)));
        }
    }

    public void LeaveShoreFrame()
    {
        if (!shoreBounds.HasValue) return;
        lastShoreZoom = transitionZoom ?? view.orthographicSize;
        shoreBounds = null;
    }

    internal void StartSailingView(Transform ship, HexWorldGenerator sea)
    {
        LeaveShoreFrame();
        SetTarget(ship);
        if (ship == null || !sea.IsReady) return;
        view.orthographic = true;
        sailingRotation = defaultFollowRotation;
        sailingZoomLimit = Mathf.Clamp(sailingHalfHeight * sea.HexSize, minZoom, maxZoom);
        ChangeScale(sailingZoomLimit.Value);
    }

    private void ChangeScale(float next)
    {
        transitionZoom = Mathf.Abs(view.orthographicSize - next) > .025f ? next : null;
    }

    public void FocusIfOutsideFrame(Vector3 point)
    {
        if (shoreBounds.HasValue)
        {
            Vector3 local = transform.InverseTransformVector(point - freeFocus);
            if (Mathf.Abs(local.x) < view.orthographicSize * view.aspect * .78f &&
                Mathf.Abs(local.y) < view.orthographicSize * .72f) return;
        }
        FocusAt(point);
    }

    private void Awake()
    {
        view = GetComponent<Camera>();
        menuPose = new Pose(transform.position, transform.rotation);
        if (view != null)
        {
            menuOrthographic = view.orthographic;
            menuSize = view.orthographicSize;
        }
        minZoom = float.IsFinite(minZoom) ? Mathf.Max(0.1f, minZoom) : 3f;
        maxZoom = float.IsFinite(maxZoom) ? Mathf.Max(minZoom, maxZoom) : Mathf.Max(minZoom, 65f);
        followSpeed = float.IsFinite(followSpeed) ? Mathf.Max(0f, followSpeed) : 5f;
        panSpeed = float.IsFinite(panSpeed) ? Mathf.Max(0f, panSpeed) : 14f;
        minPitchAboveHorizon = Mathf.Clamp(minPitchAboveHorizon, 5f, 85f);
        maxPitchAboveHorizon = Mathf.Clamp(maxPitchAboveHorizon, minPitchAboveHorizon, 89f);
        CaptureFollowPose();
    }
    private void CaptureFollowPose()
    {
        if (target == null) return;
        var pose = sailingPose != null ? sailingPose : transform;
        defaultFollowOffset = pose.position - target.position;
        defaultFollowRotation = pose.rotation;
        offset = defaultFollowOffset;
        hasFollowPose = true;
    }
    internal void ShowMenuView()
    {
        if (view == null) return;
        showingMenu = true;
        transform.SetPositionAndRotation(menuPose.position, menuPose.rotation);
        view.orthographic = menuOrthographic;
        view.orthographicSize = menuSize;
        ResetPointer();
    }

    internal void SnapToGameplayView()
    {
        showingMenu = false;
        if (view == null || (!IsFree && target == null)) return;
        if (hasFollowPose) transform.rotation = defaultFollowRotation;
        ApplyPose(0f, instant: true);
    }

    public void SetTarget(Transform focus)
    {
        target = focus;
        IsFree = false;
        sailingZoomLimit = null;
        if (target != null)
        {
            if (!hasFollowPose) CaptureFollowPose();
            offset = defaultFollowOffset;
        }
    }
    public void ResetFollowPose()
    {
        if (target == null) return;
        if (!hasFollowPose) CaptureFollowPose();
        IsFree = false;
        offset = defaultFollowOffset;
        transform.position = target.position + defaultFollowOffset;
        transform.rotation = sailingRotation = defaultFollowRotation;
    }
    public void FocusAt(Vector3 point)
    {
        IsFree = true;
        sailingZoomLimit = null;
        freeFocus = ClampFocus(point);
    }
    public void PanBy(Vector3 delta)
    {
        if (!IsFree) return;
        freeFocus = ClampFocus(freeFocus + new Vector3(delta.x, 0, delta.z));
    }
    private Vector3 ClampFocus(Vector3 point)
    {
        if (float.IsNaN(point.x) || float.IsInfinity(point.x) || float.IsNaN(point.z) || float.IsInfinity(point.z)) point = Vector3.zero;
        point.y = world != null && world.IsReady ? world.LandSurfaceHeight : point.y;
        if (shoreBounds is Bounds bounds)
        {
            point.x = Mathf.Clamp(point.x,bounds.min.x,bounds.max.x);
            point.z = Mathf.Clamp(point.z,bounds.min.z,bounds.max.z);
            return point;
        }
        if (settlement != null && settlement.IsAshore)
        {
            float padding = Mathf.Max(2f, (world != null && world.IsReady ? world.HexSize : 2f) * 1.5f);
            point = settlement.ClampToIsland(point, padding);
            point.y = world != null && world.IsReady ? world.LandSurfaceHeight : point.y;
            return point;
        }
        if (world != null && world.IsReady)
        {
            Vector3 min = world.GetTile(0, 0).worldPosition;
            Vector3 max = world.GetTile(world.Width - 1, world.Height - 1).worldPosition;
            point.x = Mathf.Clamp(point.x, min.x, max.x);
            point.z = Mathf.Clamp(point.z, min.z, max.z);
            point.y = world.LandSurfaceHeight;
        }
        return point;
    }
    public Vector2 EdgeDirection(Vector2 pointer, Vector2 viewport)
    {
        if (pointer.x < 0 || pointer.y < 0 || pointer.x > viewport.x || pointer.y > viewport.y) return Vector2.zero;
        float bandX = Mathf.Clamp(viewport.x * edgeScrollZone, 40f, 96f);
        float bandY = Mathf.Clamp(viewport.y * edgeScrollZone, 40f, 96f);
        float x = pointer.x < bandX ? -(1f - pointer.x / bandX)
            : pointer.x > viewport.x - bandX ? 1f - (viewport.x - pointer.x) / bandX : 0;
        float y = pointer.y < bandY ? -(1f - pointer.y / bandY)
            : pointer.y > viewport.y - bandY ? 1f - (viewport.y - pointer.y) / bandY : 0;
        return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
    }

    public void DragBy(Vector2 pixelDelta)
    {
        if (!IsFree || view == null) return;
        Vector3 right = transform.right; right.y = 0; right.Normalize();
        Vector3 forward = Vector3.Cross(right, Vector3.up).normalized;
        float unitsPerPixel = 2f * view.orthographicSize / Mathf.Max(1, Screen.height);
        float groundFactor = 1f / Mathf.Max(0.3f, Mathf.Sin(transform.eulerAngles.x * Mathf.Deg2Rad));
        PanBy((-right * pixelDelta.x - forward * pixelDelta.y * groundFactor) * unitsPerPixel);
    }

    public void RotateBy(Vector2 pixelDelta)
    {
        bool atSea = sailingZoomLimit.HasValue;
        if (view == null || (!IsFree && !atSea)) return;
        Vector3 focus = FocusPoint;
        Vector3 current = atSea ? offset : transform.position - focus;
        if (current == Vector3.zero) current = new Vector3(0f, 10f, -10f);

        float distance = Mathf.Clamp(current.magnitude, 4f, 140f);
        float horizontal = Mathf.Sqrt(current.x * current.x + current.z * current.z);
        float currentPitch = horizontal > 0.0001f ? Mathf.Atan2(current.y, horizontal) * Mathf.Rad2Deg : 0f;
        float targetPitch = Mathf.Clamp(currentPitch - pixelDelta.y * 0.22f, minPitchAboveHorizon, maxPitchAboveHorizon);
        float yaw = Mathf.Atan2(current.x, current.z) + (pixelDelta.x * 0.35f) * Mathf.Deg2Rad;

        Vector3 rotated = new Vector3(
            Mathf.Sin(yaw) * Mathf.Cos(targetPitch * Mathf.Deg2Rad),
            Mathf.Sin(targetPitch * Mathf.Deg2Rad),
            Mathf.Cos(yaw) * Mathf.Cos(targetPitch * Mathf.Deg2Rad)) * distance;

        transform.position = focus + rotated;
        transform.LookAt(focus, Vector3.up);
        offset = rotated;
        if (atSea) sailingRotation = transform.rotation;
    }

    private void LateUpdate()
    {
        if (showingMenu || view == null || (target == null && !IsFree)) return;
        float elapsed = Time.unscaledDeltaTime;
        if (IsChangingScale || !WorldPointer.TryRead(out var pointer))
        {
            ResetPointer();
            ApplyPose(elapsed);
            return;
        }

        Vector2 mouse = pointer.Position;
        Vector2 delta = pointer.Delta;
#if ENABLE_LEGACY_INPUT_MANAGER && !ENABLE_INPUT_SYSTEM
        delta = pointerKnown ? mouse - previousPointer : Vector2.zero;
        previousPointer = mouse;
        pointerKnown = true;
#endif
        bool overUI = WorldPointer.IsOverUi(mouse) || (settlement != null && settlement.BlocksPointer(mouse));
        if (voyage != null && voyage.isActiveAndEnabled)
        {
            Rect map = voyage.ControlsRect;
            overUI |= map.Contains(new Vector2(mouse.x, Screen.height - mouse.y));
        }
        ApplyCameraInput(mouse, delta, pointer.Scroll, true, pointer.LeftHeld, pointer.AlternateHeld, overUI, elapsed);
        ApplyPose(elapsed);
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) ResetPointer();
    }

    private void OnDisable() => ResetPointer();

    private void ResetPointer()
    {
        pointerKnown = false;
        IsCameraDragging = false;
        IsCameraRotating = false;
    }

    private void ApplyCameraInput(Vector2 mouse, Vector2 delta, float scroll, bool hasMouse,
        bool leftHeld, bool rightHeld, bool overUI, float elapsed)
    {
        if (view.orthographic && !overUI && scroll != 0f)
        {
            bool shore = shoreBounds.HasValue;
            float limit = shore ? ShoreZoomLimit(shoreBounds.Value, transform.right, transform.up) : sailingZoomLimit ?? maxZoom;
            float oldSize = view.orthographicSize;
            float next = Mathf.Clamp(oldSize * Mathf.Exp(-scroll * .12f), shore ? shoreMinZoom : minZoom, limit);
            if (shore && IsFree && scroll < 0f && next >= limit)
                FocusAt(shoreBounds.Value.center);
            else if (shore && IsFree && hasMouse && next != oldSize)
            {
                var ground = new Plane(Vector3.up,freeFocus);
                var ray = view.ScreenPointToRay(mouse);
                if (ground.Raycast(ray,out float hit))
                {
                    Vector3 aim = ray.GetPoint(hit);
                    Vector3 center = transform.position - offset;
                    Vector3 before = freeFocus;
                    PanBy((aim-center) * (1f-next/oldSize));
                    transform.position += freeFocus-before;
                }
            }
            view.orthographicSize = next;
        }
        IsCameraDragging = false;
        IsCameraRotating = false;
        if (hasMouse && !overUI && rightHeld && !leftHeld && (IsFree || sailingZoomLimit.HasValue))
        {
            IsCameraRotating = delta.sqrMagnitude > 0.001f;
            if (IsCameraRotating) RotateBy(delta);
            return;
        }

        if (IsFree && hasMouse && !overUI)
        {
            Vector3 right = transform.right; right.y = 0; right.Normalize();
            Vector3 forward = Vector3.Cross(right, Vector3.up).normalized;
            if (leftHeld && !rightHeld)
            {
                IsCameraDragging = delta.sqrMagnitude > 0.001f;
                DragBy(delta);
            }
            else if (edgeScrolling && !shoreBounds.HasValue && !rightHeld && !leftHeld)
            {

                Vector2 direction = EdgeDirection(mouse, new Vector2(Screen.width, Screen.height));
                PanBy((right * direction.x + forward * direction.y) * panSpeed
                    * Mathf.Max(0.4f, view.orthographicSize / 10f) * elapsed);
            }
        }
    }

    private void ApplyPose(float elapsed, bool instant = false)
    {


        // https://creativecommons.org/licenses/by/3.0/
        float followWeight = instant ? 1f : 1f - Mathf.Exp(-followSpeed * elapsed);
        if (transitionZoom is float zoom)
        {
            view.orthographicSize = Mathf.Lerp(view.orthographicSize, zoom, followWeight);
            if (Mathf.Abs(view.orthographicSize - zoom) <= .025f)
            {
                view.orthographicSize = zoom;
                transitionZoom = null;
            }
        }

        if (!IsFree && target != null)
        {
            if (!hasFollowPose) CaptureFollowPose();
            var rotation = sailingZoomLimit.HasValue ? sailingRotation : defaultFollowRotation;
            if (!sailingZoomLimit.HasValue) offset = defaultFollowOffset;
            transform.position = Vector3.Lerp(transform.position, target.position + offset, followWeight);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, followWeight);
            return;
        }

        transform.position = Vector3.Lerp(transform.position, freeFocus + offset, followWeight);
        if (shoreBounds.HasValue && offset.sqrMagnitude > .01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(-offset), followWeight);
    }
}