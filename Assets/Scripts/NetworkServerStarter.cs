using FishNet.Example;
using FishNet.Managing;
using UnityEngine;

[RequireComponent(typeof(NetworkHudCanvases))]
public class NetworkServerStarter : MonoBehaviour
{
    public bool isServer = false;
    private NetworkHudCanvases hud;
    private void Start()
    {
        hud = GetComponent<NetworkHudCanvases>();
        if (isServer) Invoke("Boot", 5f);
        else Invoke("ClientBoot", 1f);
    }
    public void Boot()
    {
        hud.OnClick_Server();
        Debug.Log("NETWORK INITIATED SERVER BOOT!");
    }
    public void ClientBoot()
    {
        hud.OnClick_Client();
        Debug.Log("Client connect!");
    }
}