using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public class PlayerChairSit : NetworkBehaviour
{
    public static PlayerChairSit LocalPlayer { get; private set; }

    [Header("Настройки взаимодействия")]
    public float interactDistance = 3.5f;
    public KeyCode sitKey = KeyCode.E;
    public KeyCode standUpKey = KeyCode.G;

    [Header("UI Подсказка")]
    public GameObject sitPromptUI;

    [Header("Ссылки на игрока")]
    public Animator anim;
    public Animator fpAnim;
    public FirstPersonMovement movement;
    public Rigidbody rb;
    public CapsuleCollider playerCollider;
    public FirstPersonLook playerLook;

    [Header("Поворот кости головы по сети")]
    public Transform headBone;
    public float headSmoothSpeed = 12f;
    public Vector3 headRotationOffset = Vector3.zero;

    private Camera _cam;
    private bool _isSitting = false;
    private bool _isWaitingServerApproval = false;
    private ChairSeat _currentChair;
    public bool IsSitting => _isSitting;

    private readonly SyncVar<bool> _netIsSitting = new SyncVar<bool>();
    private readonly SyncVar<Vector2> _netHeadAngles = new SyncVar<Vector2>();
    public bool IsSittingOn(ChairSeat chair) => _isSitting && _currentChair == chair;
    public void CancelWaitingApproval() => _isWaitingServerApproval = false;




    private Vector2 _currentHeadAngles;
    private float _nextHeadSendTime;

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (base.IsOwner)
        {
            LocalPlayer = this;
            _cam = GetComponentInChildren<Camera>();
            if (sitPromptUI != null) sitPromptUI.SetActive(false);
        }
    }

    private void Update()
    {
        if (!IsSpawned || !IsOwner) return;
        if (NicknameUIManager.IsNicknamePanelOpen) return;

        if (_isSitting)
        {
            if (Input.GetKeyDown(standUpKey))
            {
                StandUp();
                return;
            }

            SendSeatedHeadAngles();
            return;
        }
        if (_cam != null)
        {
            ChairSeat hoveredChair = null;
            bool isGameRunning = DurakGameManager.Instance != null && DurakGameManager.Instance.IsGameActive.Value;

            if (!isGameRunning)
            {
                Ray ray = new Ray(_cam.transform.position, _cam.transform.forward);
                if (Physics.Raycast(ray, out RaycastHit hit, interactDistance))
                {
                    ChairSeat chair = hit.collider.GetComponentInParent<ChairSeat>();
                    if (chair != null && chair.sitPoint != null && !chair.IsOccupied.Value)
                    {
                        hoveredChair = chair;
                    }
                }
            }

            if (sitPromptUI != null)
            {
                bool shouldShow = hoveredChair != null && !_isWaitingServerApproval;
                if (sitPromptUI.activeSelf != shouldShow)
                    sitPromptUI.SetActive(shouldShow);
            }

            if (hoveredChair != null && !_isWaitingServerApproval && Input.GetKeyDown(sitKey))
            {
                _isWaitingServerApproval = true;
                if (sitPromptUI != null) sitPromptUI.SetActive(false);
                hoveredChair.ServerTryOccupy();
            }
        }

        if (_cam != null)
        {
            ChairSeat hoveredChair = null;

            Ray ray = new Ray(_cam.transform.position, _cam.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, interactDistance))
            {
                ChairSeat chair = hit.collider.GetComponentInParent<ChairSeat>();
                // Показываем подсказку и разрешаем сесть ТОЛЬКО если стул свободен (!chair.IsOccupied.Value)
                if (chair != null && chair.sitPoint != null && !chair.IsOccupied.Value)
                {
                    hoveredChair = chair;
                }
            }

            if (sitPromptUI != null)
            {
                bool shouldShow = hoveredChair != null && !_isWaitingServerApproval;
                if (sitPromptUI.activeSelf != shouldShow)
                    sitPromptUI.SetActive(shouldShow);
            }

            if (hoveredChair != null && !_isWaitingServerApproval && Input.GetKeyDown(sitKey))
            {
                _isWaitingServerApproval = true;
                if (sitPromptUI != null) sitPromptUI.SetActive(false);

                // Запрашиваем посадку у сервера
                hoveredChair.ServerTryOccupy();
            }
        }
    }

    // Вызывается после подтверждения от сервера (из ChairSeat.TargetOccupyResult)
    public void ConfirmSitDown(ChairSeat chair)
    {
        _isWaitingServerApproval = false;

        if (chair == null || chair.sitPoint == null) return;

        _isSitting = true;
        _currentChair = chair;
        _currentHeadAngles = Vector2.zero;

        if (movement != null) movement.enabled = false;
        if (playerCollider != null) playerCollider.enabled = false;
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.isKinematic = true;
        }

        transform.position = chair.sitPoint.position;
        transform.rotation = chair.sitPoint.rotation;

        if (anim != null) anim.SetBool("IsPlayingDurak", true);
        if (fpAnim != null && fpAnim.gameObject.activeInHierarchy)
            fpAnim.SetBool("IsPlayingDurak", true);

        if (playerLook != null) playerLook.SetSeatedMode(true);

        ServerSyncHead(true, Vector2.zero);
    }

    private void StandUp()
    {
        if (DurakGameManager.Instance != null && DurakGameManager.Instance.IsGameActive.Value) return;
        _isSitting = false;
        _isWaitingServerApproval = false;
        _currentHeadAngles = Vector2.zero;

        if (_currentChair != null)
        {
            // Освобождаем стул на сервере
            _currentChair.ServerVacate();

            if (_currentChair.standPoint != null)
            {
                transform.position = _currentChair.standPoint.position;
                transform.rotation = _currentChair.standPoint.rotation;
            }
            _currentChair = null;
        }

        if (rb != null) rb.isKinematic = false;
        if (playerCollider != null) playerCollider.enabled = true;
        if (movement != null) movement.enabled = true;

        if (anim != null) anim.SetBool("IsPlayingDurak", false);
        if (fpAnim != null && fpAnim.gameObject.activeInHierarchy)
            fpAnim.SetBool("IsPlayingDurak", false);

        if (playerLook != null) playerLook.SetSeatedMode(false);

        ServerSyncHead(false, Vector2.zero);
    }

    private void SendSeatedHeadAngles()
    {
        if (playerLook == null) return;

        Vector3 camEuler = playerLook.transform.localEulerAngles;
        float pitch = NormalizeAngle(camEuler.x);
        float yaw = NormalizeAngle(camEuler.y);

        _currentHeadAngles = new Vector2(yaw, -pitch);

        if (Time.time >= _nextHeadSendTime)
        {
            _nextHeadSendTime = Time.time + 0.05f;
            ServerSyncHead(true, _currentHeadAngles);
        }
    }

    private void LateUpdate()
    {
        if (headBone == null) return;

        if (!IsOwner)
        {
            if (!_netIsSitting.Value) return;
            _currentHeadAngles = Vector2.Lerp(_currentHeadAngles, _netHeadAngles.Value, Time.deltaTime * headSmoothSpeed);
        }
        else
        {
            if (!_isSitting) return;
        }

        Quaternion lookRot = Quaternion.Euler(-_currentHeadAngles.y, _currentHeadAngles.x, 0f) * Quaternion.Euler(headRotationOffset);
        headBone.localRotation = headBone.localRotation * lookRot;
    }

    [ServerRpc]
    private void ServerSyncHead(bool sitting, Vector2 angles)
    {
        _netIsSitting.Value = sitting;
        _netHeadAngles.Value = angles;
    }

    private float NormalizeAngle(float angle)
    {
        if (angle > 180f) angle -= 360f;
        return angle;
    }
}
