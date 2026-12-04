using System.Net;
using System.Net.Sockets;
using Unity.Netcode;
using UnityEngine;
using CoinRush.Audio;
using CoinRush.Networking;

namespace CoinRush.UI
{
    /// <summary>
    /// LAN lobby: host or join a direct (IP + port) match with no player cap.
    /// Host starts the match once at least one client has joined.
    /// </summary>
    public class LanLobbyUI : MonoBehaviour
    {
        private const ushort DefaultPort = 7777;
        private const string DefaultIp = "127.0.0.1";

        [Header("Panels")]
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GameObject lanPanel;

        [Header("Entry (on main menu)")]
        [SerializeField] private UnityEngine.UI.Button openLanButton;

        [Header("Inputs")]
        [SerializeField] private TMPro.TMP_InputField playerNameInput;
        [SerializeField] private TMPro.TMP_InputField ipInput;
        [SerializeField] private TMPro.TMP_InputField portInput;

        [Header("Buttons")]
        [SerializeField] private UnityEngine.UI.Button hostLanButton;
        [SerializeField] private UnityEngine.UI.Button joinLanButton;
        [SerializeField] private UnityEngine.UI.Button startMatchButton;
        [SerializeField] private UnityEngine.UI.Button backButton;

        [Header("Texts")]
        [SerializeField] private TMPro.TextMeshProUGUI statusText;
        [SerializeField] private TMPro.TextMeshProUGUI playersInfoText;

        private NetworkManager _subscribedManager;
        private bool _isHosting;
        private bool _isJoining;

        private void OnEnable()
        {
            WireButtons();
            SubscribeNetwork();
        }

        private void OnDisable()
        {
            UnsubscribeNetwork();
        }

        private void Start()
        {
            if (ipInput != null && string.IsNullOrWhiteSpace(ipInput.text)) ipInput.text = DefaultIp;
            if (portInput != null && string.IsNullOrWhiteSpace(portInput.text)) portInput.text = DefaultPort.ToString();
            if (lanPanel != null) lanPanel.SetActive(false);
            if (startMatchButton != null) startMatchButton.gameObject.SetActive(false);
            if (playersInfoText != null) playersInfoText.text = string.Empty;
        }

        private void Update()
        {
            if (lanPanel == null || !lanPanel.activeSelf) return;

            NetworkManager nm = NetworkManager.Singleton;
            bool hosting = nm != null && nm.IsListening && nm.IsHost;

            if (startMatchButton != null)
            {
                startMatchButton.gameObject.SetActive(hosting);
                if (hosting)
                {
                    startMatchButton.interactable = nm.ConnectedClientsIds.Count >= 2;
                }
            }

            if (hosting && playersInfoText != null)
            {
                playersInfoText.text = $"Pemain terhubung: {nm.ConnectedClientsIds.Count}";
            }
        }

        private void WireButtons()
        {
            Wire(openLanButton, HandleOpenLan);
            Wire(hostLanButton, HandleHostLan);
            Wire(joinLanButton, HandleJoinLan);
            Wire(startMatchButton, HandleStartMatch);
            Wire(backButton, HandleBack);
        }

        private static void Wire(UnityEngine.UI.Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null) return;
            button.onClick.RemoveListener(action);
            button.onClick.AddListener(action);
        }

        private void SubscribeNetwork()
        {
            UnsubscribeNetwork();
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null) return;

            nm.OnClientConnectedCallback += HandleClientConnected;
            nm.OnClientDisconnectCallback += HandleClientDisconnected;
            _subscribedManager = nm;
        }

        private void UnsubscribeNetwork()
        {
            if (_subscribedManager == null) return;
            _subscribedManager.OnClientConnectedCallback -= HandleClientConnected;
            _subscribedManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            _subscribedManager = null;
        }

        private void HandleOpenLan()
        {
            SynthAudioManager.Instance?.PlayUiClick();
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (lanPanel != null) lanPanel.SetActive(true);
            SetStatus("Mode LAN: Host untuk membuat match, atau Join dengan IP host.");
        }

        private void HandleHostLan()
        {
            if (_isHosting || _isJoining || LobbySessionManager.Instance == null) return;
            SynthAudioManager.Instance?.PlayUiClick();

            if (!TryReadPort(out ushort port)) return;

            SubscribeNetwork();
            bool ok = LobbySessionManager.Instance.StartDirectHostUnlimited(GetPlayerName(), port);
            if (!ok)
            {
                SetStatus("Gagal memulai Host LAN. Pastikan port belum dipakai.");
                return;
            }

            _isHosting = true;
            SetBusyButtons(true);
            SetStatus($"Host aktif di {GetLocalIPv4()}:{port}. Bagikan IP ini ke pemain lain.");
        }

        private void HandleJoinLan()
        {
            if (_isHosting || _isJoining || LobbySessionManager.Instance == null) return;
            SynthAudioManager.Instance?.PlayUiClick();

            string ip = ipInput != null ? ipInput.text.Trim() : DefaultIp;
            if (string.IsNullOrEmpty(ip)) ip = DefaultIp;
            if (!IPAddress.TryParse(ip, out _))
            {
                SetStatus("Format IP tidak valid.");
                return;
            }
            if (!TryReadPort(out ushort port)) return;

            SubscribeNetwork();
            bool ok = LobbySessionManager.Instance.StartDirectClient(GetPlayerName(), ip, port);
            if (!ok)
            {
                SetStatus("Gagal memulai koneksi ke host.");
                return;
            }

            _isJoining = true;
            SetBusyButtons(true);
            SetStatus($"Menghubungkan ke {ip}:{port}...");
        }

        private void HandleStartMatch()
        {
            if (LobbySessionManager.Instance == null) return;
            SynthAudioManager.Instance?.PlayUiClick();
            LobbySessionManager.Instance.StartOnlineMatch();
        }

        private void HandleBack()
        {
            SynthAudioManager.Instance?.PlayUiClick();
            ShutdownNetwork();
            ResetState();
            if (lanPanel != null) lanPanel.SetActive(false);
            if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        }

        private void HandleClientConnected(ulong clientId)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null) return;

            if (nm.IsHost)
            {
                if (clientId != nm.LocalClientId)
                {
                    SetStatus("Pemain baru bergabung. Klik Mulai Match saat semua siap.");
                }
            }
            else if (clientId == nm.LocalClientId)
            {
                _isJoining = false;
                SetStatus("Terhubung ke host. Menunggu host memulai match...");
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null) return;

            if (nm.IsHost)
            {
                if (clientId != nm.LocalClientId)
                {
                    SetStatus("Seorang pemain keluar dari room.");
                }
                return;
            }

            if (clientId == nm.LocalClientId)
            {
                bool wasJoining = _isJoining;
                ResetState();
                SetStatus(wasJoining
                    ? "Gagal terhubung. Periksa IP, port, dan jaringan LAN."
                    : "Koneksi ke host terputus.");
            }
        }

        private void ShutdownNetwork()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
            {
                nm.Shutdown();
            }
        }

        private void ResetState()
        {
            _isHosting = false;
            _isJoining = false;
            SetBusyButtons(false);
            if (startMatchButton != null) startMatchButton.gameObject.SetActive(false);
            if (playersInfoText != null) playersInfoText.text = string.Empty;
        }

        private void SetBusyButtons(bool busy)
        {
            if (hostLanButton != null) hostLanButton.interactable = !busy;
            if (joinLanButton != null) joinLanButton.interactable = !busy;
        }

        private bool TryReadPort(out ushort port)
        {
            port = DefaultPort;
            if (portInput == null || string.IsNullOrWhiteSpace(portInput.text)) return true;

            if (!ushort.TryParse(portInput.text.Trim(), out port) || port < 1024)
            {
                SetStatus("Port tidak valid (gunakan 1024-65535).");
                return false;
            }
            return true;
        }

        private string GetPlayerName()
        {
            return playerNameInput != null ? playerNameInput.text : string.Empty;
        }

        private void SetStatus(string message)
        {
            if (statusText != null) statusText.text = message;
        }

        private static string GetLocalIPv4()
        {
            try
            {
                IPHostEntry entry = Dns.GetHostEntry(Dns.GetHostName());
                for (int i = 0; i < entry.AddressList.Length; i++)
                {
                    IPAddress addr = entry.AddressList[i];
                    if (addr.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(addr))
                    {
                        return addr.ToString();
                    }
                }
            }
            catch
            {
                // Fall through to loopback label if the LAN address cannot be resolved.
            }
            return DefaultIp;
        }
    }
}
