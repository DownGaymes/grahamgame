using FishNet.Object;
using UnityEngine;

public class PlayerModelVisibility : NetworkBehaviour
{
    [Header("Модельки")]
    [Tooltip("Модель без головы (для себя)")]
    public GameObject firstPersonModel;

    [Tooltip("Обычная модель с головой (для других)")]
    public GameObject thirdPersonModel;

    [Header("Названия слоёв")]
    public string localLayerName = "LocalModel";
    public string remoteLayerName = "ThirdPersonModel";

    public override void OnStartClient()
    {
        base.OnStartClient();

        int localLayer = LayerMask.NameToLayer(localLayerName);
        int remoteLayer = LayerMask.NameToLayer(remoteLayerName);

        if (base.IsOwner)
        {
            // Для себя: модель без головы видна камере, обычная скрыта от своей камеры (но отбрасывает тени!)
            SetLayerRecursively(firstPersonModel, localLayer);
            SetLayerRecursively(thirdPersonModel, remoteLayer);
        }
        else
        {
            // Для чужих игроков: прячем их модель без головы, показываем обычную
            firstPersonModel.SetActive(false);
            SetLayerRecursively(thirdPersonModel, 0); // Default слой, чтобы наша камера её видела
        }
    }

    private void SetLayerRecursively(GameObject obj, int newLayer)
    {
        if (obj == null) return;
        obj.layer = newLayer;
        foreach (Transform child in obj.transform)
        {
            SetLayerRecursively(child.gameObject, newLayer);
        }
    }
}
