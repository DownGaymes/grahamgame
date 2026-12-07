using FishNet.Object;
using UnityEngine;

public class FirstPersonLook : NetworkBehaviour
{
    [SerializeField]
    Transform character;
    public float sensitivity = 2;
    public float smoothing = 1.5f;

    [Header("Ограничения осмотра в кресле")]
    public float maxSeatedHorizontalAngle = 80f; // Макс. поворот головы влево/вправо
    public float minSeatedVerticalAngle = -65f;  // Макс. наклон вниз (смотреть на карты)
    public float maxSeatedVerticalAngle = 75f;   // Макс. подъём вверх

    Vector2 velocity;
    Vector2 frameVelocity;

    // Отдельные углы головы, когда сидим в кресле
    private bool _isSitting = false;
    private Vector2 _seatedVelocity;

    void Reset()
    {
        character = GetComponentInParent<FirstPersonMovement>().transform;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();

        if (!IsOwner)
        {
            gameObject.SetActive(false);
            return;
        }
        if (NicknameUIManager.IsNicknamePanelOpen) return;

        Cursor.lockState = CursorLockMode.Locked;
    }

    // Вызывается из PlayerChairSit при посадке и вставании
    public void SetSeatedMode(bool sitting)
    {
        _isSitting = sitting;
        frameVelocity = Vector2.zero;

        if (sitting)
        {
            // При посадке взгляд смотрит прямо перед собой относительно стула
            _seatedVelocity = Vector2.zero;
        }
        else
        {
            // При вставании синхронизируем угол тела, чтобы камера не дёрнулась
            velocity.x = character.localEulerAngles.y;
            velocity.y = Mathf.Clamp(_seatedVelocity.y, -90f, 90f);
        }
    }

    void Update()
    {
        if (!IsSpawned) return;
        if (NicknameUIManager.IsNicknamePanelOpen) return;
        if (!IsOwner) return;

        // Если открыт курсор (например, в меню хоста или при выборе карт мышкой) — не крутим камеру
        if (Cursor.lockState != CursorLockMode.Locked) return;

        Vector2 mouseDelta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        Vector2 rawFrameVelocity = Vector2.Scale(mouseDelta, Vector2.one * sensitivity);
        frameVelocity = Vector2.Lerp(frameVelocity, rawFrameVelocity, 1 / smoothing);

        if (_isSitting)
        {
            // В кресле: крутится ТОЛЬКО камера (голова) с ограничениями угла
            _seatedVelocity += frameVelocity;
            _seatedVelocity.x = Mathf.Clamp(_seatedVelocity.x, -maxSeatedHorizontalAngle, maxSeatedHorizontalAngle);
            _seatedVelocity.y = Mathf.Clamp(_seatedVelocity.y, minSeatedVerticalAngle, maxSeatedVerticalAngle);

            transform.localRotation = Quaternion.Euler(-_seatedVelocity.y, _seatedVelocity.x, 0f);
        }
        else
        {
            // Стоя: твой стандартный осмотр (камера по Y, всё тело по X)
            velocity += frameVelocity;
            velocity.y = Mathf.Clamp(velocity.y, -90, 90);

            transform.localRotation = Quaternion.AngleAxis(-velocity.y, Vector3.right);
            character.localRotation = Quaternion.AngleAxis(velocity.x, Vector3.up);
        }
    }
}
