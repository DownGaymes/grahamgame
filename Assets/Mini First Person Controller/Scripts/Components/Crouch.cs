using FishNet.Object;
using UnityEngine;

public class Crouch : NetworkBehaviour
{
    [Header("Animator")]
    public Animator anim;
    [Tooltip("Точное имя bool-параметра в Animator Controller")]
    public string crouchParamName = "IsCrouching";

    public KeyCode key = KeyCode.LeftControl;

    [Header("Slow Movement")]
    public FirstPersonMovement movement;
    public float movementSpeed = 2;

    [Header("Low Head & Camera Clip")]
    public Transform headToLower;
    public Camera playerCamera;
    public float crouchNearClip = 0.35f;
    public float defaultNearClip = 0.01f;

    [HideInInspector]
    public float? defaultHeadYLocalPosition;
    public float crouchYHeadPosition = 1;

    [Tooltip("Collider to lower when crouched.")]
    public CapsuleCollider colliderToLower;
    [HideInInspector]
    public float? defaultColliderHeight;

    public bool IsCrouched { get; private set; }
    public event System.Action CrouchStart, CrouchEnd;

    void Reset()
    {
        movement = GetComponentInParent<FirstPersonMovement>();
        if (movement != null)
        {
            playerCamera = movement.GetComponentInChildren<Camera>();
            if (playerCamera != null) headToLower = playerCamera.transform;
            colliderToLower = movement.GetComponentInChildren<CapsuleCollider>();
        }
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (colliderToLower && !defaultColliderHeight.HasValue)
            defaultColliderHeight = colliderToLower.height;

        // Если камера не назначена в инспекторе, пробуем найти её автоматически
        if (playerCamera == null && headToLower != null)
            playerCamera = headToLower.GetComponent<Camera>();

        // При спавне ставим стандартный клиппинг
        if (IsOwner && playerCamera != null)
            playerCamera.nearClipPlane = defaultNearClip;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        if (colliderToLower && !defaultColliderHeight.HasValue)
            defaultColliderHeight = colliderToLower.height;
    }

    void LateUpdate()
    {
        if (!IsSpawned) return;
        if (!IsOwner) return;
        if (NicknameUIManager.IsNicknamePanelOpen) return;


        if (Input.GetKey(key))
        {
            if (headToLower)
            {
                if (!defaultHeadYLocalPosition.HasValue) defaultHeadYLocalPosition = headToLower.localPosition.y;
                headToLower.localPosition = new Vector3(headToLower.localPosition.x, crouchYHeadPosition, headToLower.localPosition.z);
            }

            if (!IsCrouched)
            {
                IsCrouched = true;
                if (playerCamera != null) playerCamera.nearClipPlane = crouchNearClip; // Ставим 0.35

                ApplyColliderHeight(true);
                ServerSetCrouch(true);
                SetSpeedOverrideActive(true);
                CrouchStart?.Invoke();
            }
        }
        else
        {
            if (IsCrouched)
            {
                if (headToLower && defaultHeadYLocalPosition.HasValue)
                    headToLower.localPosition = new Vector3(headToLower.localPosition.x, defaultHeadYLocalPosition.Value, headToLower.localPosition.z);

                IsCrouched = false;
                if (playerCamera != null) playerCamera.nearClipPlane = defaultNearClip; // Возвращаем 0.01

                ApplyColliderHeight(false);
                ServerSetCrouch(false);
                SetSpeedOverrideActive(false);
                CrouchEnd?.Invoke();
            }
        }
    }

    void Update()
    {
        if (!IsSpawned) return;
        if (!IsOwner) return;
        if (anim == null) return;
        if (NicknameUIManager.IsNicknamePanelOpen) return;


        anim.SetBool(crouchParamName, IsCrouched);
    }

    [ServerRpc]
    private void ServerSetCrouch(bool crouched)
    {
        ApplyColliderHeight(crouched);
        ObserversSetCrouch(crouched);
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversSetCrouch(bool crouched)
    {
        ApplyColliderHeight(crouched);
    }

    private void ApplyColliderHeight(bool crouched)
    {
        if (!colliderToLower) return;
        if (!defaultColliderHeight.HasValue) defaultColliderHeight = colliderToLower.height;

        if (crouched)
        {
            float loweringAmount = defaultHeadYLocalPosition.HasValue
                ? defaultHeadYLocalPosition.Value - crouchYHeadPosition
                : defaultColliderHeight.Value * .5f;
            colliderToLower.height = Mathf.Max(defaultColliderHeight.Value - loweringAmount, 0);
        }
        else
        {
            colliderToLower.height = defaultColliderHeight.Value;
        }
        colliderToLower.center = Vector3.up * colliderToLower.height * .5f;
    }

    void SetSpeedOverrideActive(bool state)
    {
        if (!movement) return;
        if (state)
        {
            if (!movement.speedOverrides.Contains(SpeedOverride)) movement.speedOverrides.Add(SpeedOverride);
        }
        else
        {
            if (movement.speedOverrides.Contains(SpeedOverride)) movement.speedOverrides.Remove(SpeedOverride);
        }
    }

    float SpeedOverride() => movementSpeed;
}
