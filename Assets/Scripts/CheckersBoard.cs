using System.Collections;
using UnityEngine;
using Unity.Netcode;

public class CheckersBoard : NetworkBehaviour
{
    [Header("Modele Pionków (Prefaby)")]
    public GameObject whitePiecePrefab;
    public GameObject blackPiecePrefab;

    [Header("Modele Damek (Prefaby)")]
    public GameObject whiteKingPrefab;
    public GameObject blackKingPrefab;

    [Header("Dopasowanie do Modelu Szachownicy")]
    [Tooltip("Wysokość Y powierzchni szachownicy, na której mają stać pionki")]
    public float pieceHeight = 0.0f;
    [Tooltip("Pozycja X i Z środka pola [0, 0] na Twoim modelu szachownicy")]
    public Vector2 boardStartXZ = Vector2.zero;
    [Tooltip("Odległość między środkami sąsiednich pól (zwykle 1.0)")]
    public float tileSize = 1.0f;

    [Header("Ustawienia Chwytania (Drag & Drop)")]
    public float dragHeight = 0.8f;
    [Tooltip("Jak szeroko wokół środka pionka można kliknąć, żeby go złapać")]
    public float pickRadius = 0.65f;
    public float wiggleSpeed = 14f;
    public float wiggleAmount = 10f;

    [Header("Siatka Pomocnicza (Gizmos)")]
    public bool showGridGizmos = true;

    [Header("Tryb Gry")]
    public bool isSingleplayerMode = false;

    [Header("Lobby i Odliczanie (Multiplayer)")]
    [SerializeField] private float startCountdownDuration = 3f;

    [Header("Menu i Ekran Końca Gry")]
    [SerializeField] private GameObject menuObject;
    [SerializeField] private GameObject winBannerObject;
    [SerializeField] private GameObject loseBannerObject;
    [SerializeField] private float returnToMenuDelay = 5f;

    // --- ZMIENNE SIECIOWE (READY / START) ---
    private NetworkVariable<bool> hostReady = new NetworkVariable<bool>(false);
    private NetworkVariable<bool> clientReady = new NetworkVariable<bool>(false);
    private NetworkVariable<bool> isCountingDown = new NetworkVariable<bool>(false);
    private NetworkVariable<float> countdownTimer = new NetworkVariable<float>(0f);
    private NetworkVariable<bool> matchStarted = new NetworkVariable<bool>(false);
    private NetworkVariable<int> connectedPlayersCount = new NetworkVariable<int>(0);

    private GameObject[,] pieces = new GameObject[8, 8];
    private bool[,] isKing = new bool[8, 8];

    public bool isWhiteTurn = true;
    private bool gameEnded = false;
    private string fallbackEndText = "";

    private GameObject draggedPiece = null;
    private Vector2Int dragStartCoord;
    private Vector3 dragStartPos;
    private Quaternion dragStartRot;
    private Camera mainCamera;

    private Plane boardPlane;

    private void Awake()
    {
        if (menuObject == null)
        {
            ServerBrowserUI browser = FindObjectOfType<ServerBrowserUI>(true);
            if (browser != null)
            {
                menuObject = browser.gameObject;
            }
        }

        HideEndBanners();
    }

    private void Start()
    {
        mainCamera = Camera.main;
        boardPlane = new Plane(Vector3.up, new Vector3(0, pieceHeight, 0));
        SpawnPieces();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            ResetLobbyStateServer();
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
            UpdateConnectedPlayersCountServer();
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }

    private void OnClientConnected(ulong clientId)
    {
        if (!IsServer) return;
        UpdateConnectedPlayersCountServer();
    }

    private void OnClientDisconnected(ulong clientId)
    {
        if (!IsServer) return;
        UpdateConnectedPlayersCountServer();

        if (!matchStarted.Value)
        {
            hostReady.Value = false;
            clientReady.Value = false;
            isCountingDown.Value = false;
            countdownTimer.Value = 0f;
        }
    }

    private void UpdateConnectedPlayersCountServer()
    {
        if (NetworkManager.Singleton != null)
        {
            connectedPlayersCount.Value = NetworkManager.Singleton.ConnectedClientsIds.Count;
        }
    }

    private void ResetLobbyStateServer()
    {
        hostReady.Value = false;
        clientReady.Value = false;
        isCountingDown.Value = false;
        countdownTimer.Value = 0f;
        matchStarted.Value = false;
    }

    public void StartSingleplayerMode()
    {
        StopAllCoroutines();

        if (mainCamera == null) mainCamera = Camera.main;
        boardPlane = new Plane(Vector3.up, new Vector3(0, pieceHeight, 0));

        ResetBoardState();
        isSingleplayerMode = true;
        isWhiteTurn = true;
        gameEnded = false;
        HideEndBanners();
        SpawnPieces();

        Debug.Log("Uruchomiono tryb SINGLEPLAYER (grasz oboma kolorami na zmianę).");
    }

    public void ToggleReady()
    {
        if (isSingleplayerMode || gameEnded || matchStarted.Value) return;
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) return;
        if (connectedPlayersCount.Value < 2) return;

        ToggleReadyServerRpc();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.O))
        {
            showGridGizmos = !showGridGizmos;
            Debug.Log($"Siatka pomocnicza (Gizmos): {(showGridGizmos ? "WŁĄCZONA" : "WYŁĄCZONA")}");
        }

        // Odliczanie do startu meczu (liczy tylko serwer)
        if (IsServer && !isSingleplayerMode && !gameEnded && isCountingDown.Value && !matchStarted.Value)
        {
            if (connectedPlayersCount.Value < 2 || !hostReady.Value || !clientReady.Value)
            {
                isCountingDown.Value = false;
                countdownTimer.Value = 0f;
            }
            else
            {
                countdownTimer.Value -= Time.deltaTime;
                if (countdownTimer.Value <= 0f)
                {
                    countdownTimer.Value = 0f;
                    isCountingDown.Value = false;
                    matchStarted.Value = true;
                    Debug.Log("Odliczanie zakończone - START GRY!");
                }
            }
        }

        if (gameEnded) return;

        bool netActive = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        if (!netActive && !isSingleplayerMode) return;

        // W multiplayerze blokujemy ruchy dopóki nie skończy się odliczanie
        if (!isSingleplayerMode && !matchStarted.Value) return;

        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return;

        boardPlane = new Plane(Vector3.up, new Vector3(0, pieceHeight, 0));
        HandleDragAndDrop();
    }

    private Vector3 GridToWorldPos(int x, int z, float y)
    {
        float worldX = boardStartXZ.x + x * tileSize;
        float worldZ = boardStartXZ.y + z * tileSize;
        return new Vector3(worldX, y, worldZ);
    }

    private void HandleDragAndDrop()
    {
        if (Input.GetMouseButtonDown(0))
        {
            if (TryGetClickedPieceCoord(out Vector2Int coord))
            {
                bool isPieceWhite = IsPieceWhiteAt(coord.x, coord.y);

                bool canControlPiece;
                if (isSingleplayerMode)
                {
                    canControlPiece = (isPieceWhite == isWhiteTurn);
                }
                else
                {
                    bool isMyTurn = (NetworkManager.Singleton.IsHost && isWhiteTurn) || (!NetworkManager.Singleton.IsHost && !isWhiteTurn);
                    canControlPiece = isMyTurn && (isPieceWhite == isWhiteTurn);
                }

                if (canControlPiece)
                {
                    draggedPiece = pieces[coord.x, coord.y];
                    dragStartCoord = coord;
                    dragStartPos = draggedPiece.transform.position;
                    dragStartRot = draggedPiece.transform.rotation;
                }
            }
        }

        if (draggedPiece != null && Input.GetMouseButton(0))
        {
            Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
            if (boardPlane.Raycast(ray, out float distance))
            {
                Vector3 hitPoint = ray.GetPoint(distance);
                float wiggleX = Mathf.Sin(Time.time * wiggleSpeed) * wiggleAmount;
                float wiggleZ = Mathf.Cos(Time.time * wiggleSpeed * 0.8f) * wiggleAmount;

                draggedPiece.transform.position = new Vector3(hitPoint.x, pieceHeight + dragHeight, hitPoint.z);
                draggedPiece.transform.rotation = dragStartRot * Quaternion.Euler(wiggleX, 0, wiggleZ);
            }
        }

        if (draggedPiece != null && Input.GetMouseButtonUp(0))
        {
            Vector2Int targetCoord = GetMouseBoardCoordinates();
            bool moveSuccessful = false;

            if (IsValidCoord(targetCoord.x, targetCoord.y))
            {
                if (TryGetValidMove(dragStartCoord.x, dragStartCoord.y, targetCoord.x, targetCoord.y, out Vector2Int capturedCoord))
                {
                    if (isSingleplayerMode)
                    {
                        ExecuteMove(dragStartCoord.x, dragStartCoord.y, targetCoord.x, targetCoord.y, capturedCoord);
                        AfterMoveTurnOrWinCheck();
                    }
                    else
                    {
                        SubmitMoveServerRpc(dragStartCoord.x, dragStartCoord.y, targetCoord.x, targetCoord.y);
                    }
                    moveSuccessful = true;
                }
            }

            if (!moveSuccessful)
            {
                draggedPiece.transform.position = dragStartPos;
            }

            draggedPiece.transform.rotation = dragStartRot;
            draggedPiece = null;
        }
    }

    private void AfterMoveTurnOrWinCheck()
    {
        if (CheckAndTriggerWinIfNeeded())
        {
            return;
        }

        isWhiteTurn = !isWhiteTurn;
        Debug.Log(isWhiteTurn ? "Tura BIAŁYCH (Pingwiny)" : "Tura CZARNYCH (Foki)");
    }

    private bool CheckAndTriggerWinIfNeeded()
    {
        int whiteCount = 0;
        int blackCount = 0;

        for (int x = 0; x < 8; x++)
        {
            for (int z = 0; z < 8; z++)
            {
                if (pieces[x, z] != null)
                {
                    if (IsPieceWhiteAt(x, z)) whiteCount++;
                    else blackCount++;
                }
            }
        }

        if (blackCount == 0 || whiteCount == 0)
        {
            bool whiteWon = blackCount == 0;
            TriggerEndSequence(whiteWon);
            return true;
        }

        return false;
    }

    private bool DidLocalPlayerWin(bool whiteWon)
    {
        if (isSingleplayerMode)
        {
            return whiteWon;
        }

        bool isLocalHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;
        return isLocalHost ? whiteWon : !whiteWon;
    }

    private void TriggerEndSequence(bool whiteWon)
    {
        if (gameEnded) return;
        gameEnded = true;
        draggedPiece = null;

        bool localWon = DidLocalPlayerWin(whiteWon);
        ShowEndBannerForLocalPlayer(localWon);

        StartCoroutine(ReturnToMenuAfterDelay());
    }

    private void ShowEndBannerForLocalPlayer(bool localWon)
    {
        HideEndBanners();

        if (localWon)
        {
            if (winBannerObject != null) winBannerObject.SetActive(true);
            else fallbackEndText = "YOU WON";
        }
        else
        {
            if (loseBannerObject != null) loseBannerObject.SetActive(true);
            else fallbackEndText = "YOU LOST";
        }
    }

    private void HideEndBanners()
    {
        fallbackEndText = "";
        if (winBannerObject != null) winBannerObject.SetActive(false);
        if (loseBannerObject != null) loseBannerObject.SetActive(false);
    }

    private IEnumerator ReturnToMenuAfterDelay()
    {
        yield return new WaitForSeconds(returnToMenuDelay);

        HideEndBanners();

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            NetworkManager.Singleton.Shutdown();
        }

        isSingleplayerMode = false;
        isWhiteTurn = true;
        gameEnded = false;
        ResetBoardState();
        SpawnPieces();

        if (menuObject != null)
        {
            menuObject.SetActive(true);
        }
    }

    private void OnGUI()
    {
        // 1. Napis końca gry (jeśli nie podpięto własnych obiektów UI)
        if (!string.IsNullOrEmpty(fallbackEndText))
        {
            GUIStyle endStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 64,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            endStyle.normal.textColor = Color.white;

            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), fallbackEndText, endStyle);
            return;
        }

        // 2. Panel Ready + Odliczanie w trybie multiplayer
        bool netActive = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        if (!netActive || isSingleplayerMode || gameEnded || matchStarted.Value) return;

        GUIStyle infoStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 26,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        infoStyle.normal.textColor = Color.white;

        if (connectedPlayersCount.Value < 2)
        {
            GUI.Label(new Rect(0, Screen.height * 0.5f - 40f, Screen.width, 80f), "Oczekiwanie na drugiego gracza...", infoStyle);
            return;
        }

        bool isLocalHost = NetworkManager.Singleton.IsHost;
        bool isLocalReady = isLocalHost ? hostReady.Value : clientReady.Value;
        bool isOpponentReady = isLocalHost ? clientReady.Value : hostReady.Value;

        // Odliczanie na środku ekranu
        if (isCountingDown.Value)
        {
            int secondsLeft = Mathf.CeilToInt(countdownTimer.Value);
            GUIStyle countdownStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 84,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            countdownStyle.normal.textColor = Color.yellow;

            GUI.Label(new Rect(0, Screen.height * 0.3f - 60f, Screen.width, 120f), secondsLeft.ToString(), countdownStyle);
        }

        // Status przeciwnika
        string opponentStatus = isOpponentReady ? "Przeciwnik: READY" : "Przeciwnik: NIE GOTOWY";
        GUI.Label(new Rect(0, Screen.height * 0.55f - 50f, Screen.width, 40f), opponentStatus, infoStyle);

        // Przycisk READY (zielony gdy zaznaczony)
        float btnWidth = 220f;
        float btnHeight = 65f;
        Rect btnRect = new Rect((Screen.width - btnWidth) * 0.5f, Screen.height * 0.55f, btnWidth, btnHeight);

        GUIStyle buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 28,
            fontStyle = FontStyle.Bold
        };

        Color prevBgColor = GUI.backgroundColor;
        GUI.backgroundColor = isLocalReady ? Color.green : Color.white;

        if (GUI.Button(btnRect, isLocalReady ? "READY ✓" : "READY", buttonStyle))
        {
            ToggleReady();
        }

        GUI.backgroundColor = prevBgColor;
    }

    private bool TryGetClickedPieceCoord(out Vector2Int bestCoord)
    {
        bestCoord = new Vector2Int(-1, -1);
        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);

        if (!boardPlane.Raycast(ray, out float distance))
            return false;

        Vector3 hitPoint = ray.GetPoint(distance);
        float maxDistSqr = (pickRadius * tileSize) * (pickRadius * tileSize);
        float bestDistSqr = maxDistSqr;

        for (int x = 0; x < 8; x++)
        {
            for (int z = 0; z < 8; z++)
            {
                if (pieces[x, z] == null) continue;

                Vector3 pieceCenterXZ = GridToWorldPos(x, z, pieceHeight);
                float dx = hitPoint.x - pieceCenterXZ.x;
                float dz = hitPoint.z - pieceCenterXZ.z;
                float distSqr = dx * dx + dz * dz;

                if (distSqr <= bestDistSqr)
                {
                    bestDistSqr = distSqr;
                    bestCoord = new Vector2Int(x, z);
                }
            }
        }

        return IsValidCoord(bestCoord.x, bestCoord.y);
    }

    // --- SEKCJA SIECIOWA (RPC) ---

    [ServerRpc(RequireOwnership = false)]
    private void ToggleReadyServerRpc(ServerRpcParams rpcParams = default)
    {
        if (gameEnded || matchStarted.Value) return;
        if (connectedPlayersCount.Value < 2) return;

        ulong senderClientId = rpcParams.Receive.SenderClientId;
        bool isHostSender = (senderClientId == NetworkManager.ServerClientId);

        if (isHostSender)
        {
            hostReady.Value = !hostReady.Value;
        }
        else
        {
            clientReady.Value = !clientReady.Value;
        }

        if (hostReady.Value && clientReady.Value)
        {
            countdownTimer.Value = startCountdownDuration;
            isCountingDown.Value = true;
        }
        else
        {
            isCountingDown.Value = false;
            countdownTimer.Value = 0f;
        }
    }

    [ServerRpc(RequireOwnership = false)]
    private void SubmitMoveServerRpc(int startX, int startZ, int endX, int endZ, ServerRpcParams rpcParams = default)
    {
        if (gameEnded || !matchStarted.Value) return;

        ulong senderClientId = rpcParams.Receive.SenderClientId;
        bool isHostSender = (senderClientId == NetworkManager.ServerClientId);

        if ((isHostSender && !isWhiteTurn) || (!isHostSender && isWhiteTurn))
        {
            Debug.LogWarning("Odrzucono ruch z sieci: Nie Twoja tura!");
            return;
        }

        if (!TryGetValidMove(startX, startZ, endX, endZ, out _))
        {
            return;
        }

        ExecuteMoveClientRpc(startX, startZ, endX, endZ);
    }

    [ClientRpc]
    private void ExecuteMoveClientRpc(int startX, int startZ, int endX, int endZ)
    {
        if (TryGetValidMove(startX, startZ, endX, endZ, out Vector2Int capturedCoord))
        {
            ExecuteMove(startX, startZ, endX, endZ, capturedCoord);
            AfterMoveTurnOrWinCheck();
        }
    }

    // -----------------------------

    private Vector2Int GetMouseBoardCoordinates()
    {
        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
        if (boardPlane.Raycast(ray, out float distance))
        {
            Vector3 hitPoint = ray.GetPoint(distance);
            float safeTileSize = Mathf.Max(0.0001f, tileSize);
            int x = Mathf.RoundToInt((hitPoint.x - boardStartXZ.x) / safeTileSize);
            int z = Mathf.RoundToInt((hitPoint.z - boardStartXZ.y) / safeTileSize);
            return new Vector2Int(x, z);
        }
        return new Vector2Int(-1, -1);
    }

    private bool IsValidCoord(int x, int z)
    {
        return x >= 0 && x < 8 && z >= 0 && z < 8;
    }

    private bool IsPieceWhiteAt(int x, int z)
    {
        return pieces[x, z] != null && pieces[x, z].name.StartsWith("Bialy_");
    }

    private void ResetBoardState()
    {
        draggedPiece = null;

        for (int x = 0; x < 8; x++)
        {
            for (int z = 0; z < 8; z++)
            {
                if (pieces[x, z] != null)
                {
                    Destroy(pieces[x, z]);
                    pieces[x, z] = null;
                }
                isKing[x, z] = false;
            }
        }
    }

    private void SpawnPieces()
    {
        for (int x = 0; x < 8; x++)
        {
            for (int z = 0; z < 8; z++)
            {
                if ((x + z) % 2 != 0)
                {
                    if (z < 3)
                    {
                        SpawnSinglePiece(blackPiecePrefab, x, z, false);
                    }
                    else if (z > 4)
                    {
                        SpawnSinglePiece(whitePiecePrefab, x, z, true);
                    }
                }
            }
        }
    }

    private void SpawnSinglePiece(GameObject prefab, int x, int z, bool isWhite)
    {
        if (prefab == null) return;

        GameObject piece = Instantiate(prefab, GridToWorldPos(x, z, pieceHeight), prefab.transform.rotation, transform);
        piece.name = (isWhite ? "Bialy_" : "Czarny_") + $"{x}_{z}";

        pieces[x, z] = piece;
        isKing[x, z] = false;
    }

    private bool TryGetValidMove(int startX, int startZ, int endX, int endZ, out Vector2Int capturedCoord)
    {
        capturedCoord = new Vector2Int(-1, -1);

        if (!IsValidCoord(startX, startZ) || !IsValidCoord(endX, endZ)) return false;
        if (pieces[startX, startZ] == null || pieces[endX, endZ] != null) return false;

        int diffX = endX - startX;
        int diffZ = endZ - startZ;
        int absX = Mathf.Abs(diffX);
        int absZ = Mathf.Abs(diffZ);

        if (absX == 0 || absX != absZ) return false;

        int stepX = diffX > 0 ? 1 : -1;
        int stepZ = diffZ > 0 ? 1 : -1;
        bool pieceIsKing = isKing[startX, startZ];
        bool movingPieceWhite = IsPieceWhiteAt(startX, startZ);

        if (!pieceIsKing)
        {
            if (absX == 1)
            {
                int allowedDirZ = movingPieceWhite ? -1 : 1;
                return diffZ == allowedDirZ;
            }

            if (absX == 2)
            {
                int allowedDirZ = movingPieceWhite ? -2 : 2;
                if (diffZ != allowedDirZ) return false;

                int midX = startX + stepX;
                int midZ = startZ + stepZ;

                if (pieces[midX, midZ] != null && IsPieceWhiteAt(midX, midZ) != movingPieceWhite)
                {
                    capturedCoord = new Vector2Int(midX, midZ);
                    return true;
                }
            }

            return false;
        }

        int enemyCount = 0;
        Vector2Int foundEnemyCoord = new Vector2Int(-1, -1);

        for (int step = 1; step < absX; step++)
        {
            int cx = startX + step * stepX;
            int cz = startZ + step * stepZ;

            if (pieces[cx, cz] != null)
            {
                if (IsPieceWhiteAt(cx, cz) == movingPieceWhite)
                {
                    return false;
                }

                enemyCount++;
                foundEnemyCoord = new Vector2Int(cx, cz);

                if (enemyCount > 1) return false;
            }
        }

        if (enemyCount == 0)
        {
            return true;
        }

        capturedCoord = foundEnemyCoord;
        return true;
    }

    private void ExecuteMove(int startX, int startZ, int endX, int endZ, Vector2Int capturedCoord)
    {
        GameObject piece = pieces[startX, startZ];
        bool pieceIsKing = isKing[startX, startZ];

        if (IsValidCoord(capturedCoord.x, capturedCoord.y) && pieces[capturedCoord.x, capturedCoord.y] != null)
        {
            Destroy(pieces[capturedCoord.x, capturedCoord.y]);
            pieces[capturedCoord.x, capturedCoord.y] = null;
            isKing[capturedCoord.x, capturedCoord.y] = false;
        }

        piece.transform.position = GridToWorldPos(endX, endZ, pieceHeight);
        pieces[endX, endZ] = piece;
        pieces[startX, startZ] = null;

        isKing[endX, endZ] = pieceIsKing;
        isKing[startX, startZ] = false;

        CheckPromotion(endX, endZ);
    }

    private void CheckPromotion(int x, int z)
    {
        bool pieceIsWhite = IsPieceWhiteAt(x, z);
        if ((pieceIsWhite && z == 0) || (!pieceIsWhite && z == 7))
        {
            if (!isKing[x, z])
            {
                GameObject currentPiece = pieces[x, z];
                if (currentPiece == null) return;

                GameObject kingPrefab = pieceIsWhite ? whiteKingPrefab : blackKingPrefab;

                if (kingPrefab == null)
                {
                    Debug.LogWarning("Brak przypisanego prefabu damki w Inspektorze!");
                    return;
                }

                Vector3 targetPos = GridToWorldPos(x, z, pieceHeight);
                Quaternion targetRot = kingPrefab.transform.rotation;

                Destroy(currentPiece);

                GameObject kingPiece = Instantiate(kingPrefab, targetPos, targetRot, transform);
                kingPiece.name = (pieceIsWhite ? "Bialy_Damka_" : "Czarny_Damka_") + $"{x}_{z}";

                pieces[x, z] = kingPiece;
                isKing[x, z] = true;

                Debug.Log($"Pionek na [{x}, {z}] awansował na DAMKĘ!");
            }
        }
    }

    private void OnDrawGizmos()
    {
        if (!showGridGizmos) return;

        float safeTileSize = Mathf.Max(0.0001f, tileSize);

        Gizmos.color = new Color(0f, 1f, 0.5f, 0.85f);
        for (int x = 0; x < 8; x++)
        {
            for (int z = 0; z < 8; z++)
            {
                Vector3 center = new Vector3(
                    boardStartXZ.x + x * safeTileSize,
                    pieceHeight,
                    boardStartXZ.y + z * safeTileSize
                );
                Gizmos.DrawWireCube(center, new Vector3(safeTileSize, 0.02f, safeTileSize));
            }
        }

        Gizmos.color = Color.red;
        Gizmos.DrawSphere(new Vector3(boardStartXZ.x, pieceHeight, boardStartXZ.y), safeTileSize * 0.12f);

        Gizmos.color = Color.cyan;
        Gizmos.DrawSphere(new Vector3(
            boardStartXZ.x + 7 * safeTileSize,
            pieceHeight,
            boardStartXZ.y + 7 * safeTileSize
        ), safeTileSize * 0.12f);

        if (pieces != null)
        {
            Gizmos.color = new Color(1f, 0.85f, 0f, 0.35f);
            for (int x = 0; x < 8; x++)
            {
                for (int z = 0; z < 8; z++)
                {
                    if (pieces[x, z] != null)
                    {
                        Vector3 center = new Vector3(
                            boardStartXZ.x + x * safeTileSize,
                            pieceHeight,
                            boardStartXZ.y + z * safeTileSize
                        );
                        Gizmos.DrawWireSphere(center, pickRadius * safeTileSize);
                    }
                }
            }
        }
    }
}