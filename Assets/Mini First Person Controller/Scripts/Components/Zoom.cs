using FishNet.Object;
using UnityEngine;

[ExecuteInEditMode]
public class Zoom : NetworkBehaviour
{
    Camera camera;
    public float defaultFOV = 60;
    public float maxZoomFOV = 15;
    [Range(0, 1)]
    public float currentZoom;
    public float sensitivity = 1;

    void Awake()
    {
        camera = GetComponent<Camera>();
        if (camera) defaultFOV = camera.fieldOfView;
    }

    void Update()
    {
        if (!IsSpawned) return;
        if (NicknameUIManager.IsNicknamePanelOpen) return;

        if (!IsOwner) return; // Зум работает только для владельца камеры

        currentZoom += Input.mouseScrollDelta.y * sensitivity * .05f;
        currentZoom = Mathf.Clamp01(currentZoom);
        camera.fieldOfView = Mathf.Lerp(defaultFOV, maxZoomFOV, currentZoom);
    }
}