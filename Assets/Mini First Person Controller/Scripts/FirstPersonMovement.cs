using FishNet.Object;
using FishNet.Component.Animating;
using System.Collections.Generic;
using UnityEngine;

public class FirstPersonMovement : NetworkBehaviour
{
    public float speed = 5;

    [Header("Running")]
    public bool canRun = true;
    public bool IsRunning { get; private set; }
    public float runSpeed = 9;
    public KeyCode runningKey = KeyCode.LeftShift;

    [Header("Animation binding")]
    public Animator anim;
    public Animator fpAnim;
    public NetworkAnimator netanim;

    Rigidbody rigidbody;
    public List<System.Func<float>> speedOverrides = new List<System.Func<float>>();

    [Header("Animation Settings")]
    public float minMoveSpeed = 0.1f;

    [Header("Названия слоёв")]
    public string localLayerName = "LocalModel";
    public string remoteLayerName = "ThirdPersonModel";
    public GameObject localCanvas;

    void Awake()
    {
        rigidbody = GetComponent<Rigidbody>();
    }

    void FixedUpdate()
    {
        if (!IsSpawned) return;
        if (!IsOwner) return;

        // Если открыто окно ника — останавливаем персонажа и не читаем клавиши
        if (NicknameUIManager.IsNicknamePanelOpen)
        {
            IsRunning = false;
            rigidbody.velocity = new Vector3(0, rigidbody.velocity.y, 0);
            return;
        }

        // Проверяем зажатый Shift (и что персонаж не в приседе)
        bool isCrouched = anim != null && anim.GetBool("IsCrouched");
        IsRunning = canRun && !isCrouched && Input.GetKey(runningKey);

        float targetMovingSpeed = IsRunning ? runSpeed : speed;
        if (speedOverrides.Count > 0)
        {
            targetMovingSpeed = speedOverrides[speedOverrides.Count - 1]();
        }

        Vector2 targetVelocity = new Vector2(Input.GetAxis("Horizontal") * targetMovingSpeed, Input.GetAxis("Vertical") * targetMovingSpeed);

        rigidbody.velocity = transform.rotation * new Vector3(targetVelocity.x, rigidbody.velocity.y, targetVelocity.y);
    }

    void Update()
    {
        if (!IsSpawned) return;
        if (!IsOwner) return;
        if (anim == null) return;

        // Проверяем, двигается ли игрок вообще (отвязано от порога скорости бега)
        Vector3 horizontalVelocity = new Vector3(rigidbody.velocity.x, 0, rigidbody.velocity.z);
        bool isMoving = horizontalVelocity.magnitude > minMoveSpeed;
        bool isCrouched = anim.GetBool("IsCrouched");

        // Бежит = двигается + нажат Shift (IsRunning) + не сидит
        bool isRunningAnim = isMoving && IsRunning && !isCrouched;
        // Идёт = двигается, но не бежит
        bool isWalkingAnim = isMoving && !isRunningAnim;

        // Обновляем основную модель
        anim.SetBool("IsWalking", isWalkingAnim);
        anim.SetBool("IsRunning", isRunningAnim);

        // Обновляем FP-модель напрямую теми же переменными
        if (fpAnim != null && fpAnim.gameObject.activeInHierarchy)
        {
            fpAnim.SetBool("IsWalking", isWalkingAnim);
            fpAnim.SetBool("IsRunning", isRunningAnim);
            fpAnim.SetBool("IsCrouched", isCrouched);
        }
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        Visibility();
        if (!base.IsOwner) localCanvas.SetActive(false);
    }

    void Visibility()
    {
        int localLayer = LayerMask.NameToLayer(localLayerName);
        int remoteLayer = LayerMask.NameToLayer(remoteLayerName);

        if (localLayer == -1 || remoteLayer == -1)
        {
            Debug.LogError($"Слой не найден! Проверьте в Edit -> Project Settings -> Tags and Layers: '{localLayerName}' и '{remoteLayerName}'");
            return;
        }

        if (IsOwner)
        {
            SetLayerRecursively(fpAnim.gameObject, localLayer);
            SetLayerRecursively(anim.gameObject, remoteLayer);
        }
        else
        {
            fpAnim.gameObject.SetActive(false);
            SetLayerRecursively(anim.gameObject, 0);
        }
    }

    void SetLayerRecursively(GameObject obj, int newLayer)
    {
        if (obj == null) return;
        obj.layer = newLayer;
        foreach (Transform child in obj.transform)
        {
            SetLayerRecursively(child.gameObject, newLayer);
        }
    }
}
