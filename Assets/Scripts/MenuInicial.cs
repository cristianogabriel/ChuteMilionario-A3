using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using LootLocker.Requests;

public class MenuInicial : MonoBehaviour
{
    [SerializeField] private string nomeCenaJogo = "chutemilionario4";

    private RectTransform tituloTransform;
    private float tempoAnimacao;
    private TMP_InputField campoNome;

    void Awake()
    {
        MontarTela();
    }

    void Update()
    {
        if (tituloTransform == null) return;

        tempoAnimacao += Time.unscaledDeltaTime;
        float escala = 1f + Mathf.Sin(tempoAnimacao * 1.6f) * 0.018f;
        tituloTransform.localScale = new Vector3(escala, escala, 1f);
    }

   public void Jogar()
{
    string nome = campoNome != null ? campoNome.text.Trim() : "";

    if (string.IsNullOrEmpty(nome))
        nome = "Jogador";

    PlayerPrefs.SetString("NomeJogador", nome);
    PlayerPrefs.Save();

    SceneManager.LoadScene(nomeCenaJogo);
}
    public void Sair()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

  

private void AbrirRanking()
{
    GameObject canvas = GameObject.Find("CanvasMenu");

    if (canvas == null)
    {
        Debug.LogError("CanvasMenu não encontrado!");
        return;
    }

    if (canvas.transform.Find("PainelRanking") != null)
        return;

    // Cria o painel do ranking
    GameObject painel = new GameObject(
        "PainelRanking",
        typeof(RectTransform),
        typeof(Image)
    );

    painel.transform.SetParent(canvas.transform, false);

    RectTransform rect = painel.GetComponent<RectTransform>();
    rect.sizeDelta = new Vector2(1100f, 940f);
    rect.anchoredPosition = Vector2.zero;

    Image fundo = painel.GetComponent<Image>();
    fundo.color = new Color(0.06f, 0.10f, 0.20f, 1f);

    // Cria o texto
    GameObject textoObj = new GameObject(
        "TextoRanking",
        typeof(RectTransform),
        typeof(TextMeshProUGUI)
    );

    textoObj.transform.SetParent(painel.transform, false);

    RectTransform textoRect = textoObj.GetComponent<RectTransform>();
    textoRect.sizeDelta = new Vector2(1000f, 740f);
    textoRect.anchoredPosition = new Vector2(0f, 25f);

    TextMeshProUGUI texto = textoObj.GetComponent<TextMeshProUGUI>();
    texto.fontSize = 36;
    texto.color = Color.white;
    texto.alignment = TextAlignmentOptions.Center;
    texto.raycastTarget = false;

    texto.text = "RANKING GLOBAL\n\nConectando ao LootLocker...";

    // Botão para voltar ao menu
    CriarBotao(
        painel.transform,
        "BotaoVoltarRanking",
        "VOLTAR",
        new Vector2(0f, -395f),
        TemaUI.AzulBotao,
        Color.white,
        () => Destroy(painel)
    );

    string identificador =
        PlayerPrefs.GetString("LootLockerGuestId", "");

    LootLockerSDKManager.StartGuestSession(identificador, sessao =>
    {
        if (texto == null) return;

        if (!sessao.success)
        {
            texto.text = "Erro ao conectar ao ranking.";
            Debug.LogError(sessao.errorData.ToString());
            return;
        }

        if (!string.IsNullOrEmpty(sessao.player_identifier))
        {
            PlayerPrefs.SetString(
                "LootLockerGuestId",
                sessao.player_identifier
            );
            PlayerPrefs.Save();
        }

        LootLockerSDKManager.GetScoreList(
            "chute_milionario",
            10,
            0,
            resposta =>
            {
                if (texto == null) return;

                if (!resposta.success)
                {
                    texto.text = "Erro ao carregar o ranking.";
                    Debug.LogError(resposta.errorData.ToString());
                    return;
                }

                string linhas = "RANKING GLOBAL\n\n";

                if (resposta.items == null ||
                    resposta.items.Length == 0)
                {
                    linhas += "Nenhuma pontuação registrada.";
                }
                else
                {
                    foreach (var item in resposta.items)
                    {
                        string nome = "Jogador";

                        if (item.player != null &&
                            !string.IsNullOrEmpty(item.player.name))
                        {
                            nome = item.player.name;
                        }

                        linhas += item.rank + "º  " + nome +
                            "  -  R$ " + item.score.ToString("N0") +
                            "\n";
                    }
                }

                texto.text = linhas;
                Debug.Log("Ranking global carregado!");
            }
        );
    });
}

  private void MontarTela()
    {
        GameObject canvasGo = new GameObject("CanvasMenu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        CriarFundo(canvasGo.transform);
        tituloTransform = CriarTitulo(canvasGo.transform).rectTransform;
        CriarSubtitulo(canvasGo.transform);
        CriarCampoNome(canvasGo.transform);
       
CriarBotao(canvasGo.transform, "BotaoJogar", "JOGAR", new Vector2(0f, -85f),
    TemaUI.OuroBotao, Color.black, Jogar);

CriarBotao(canvasGo.transform, "BotaoRanking", "RANKING", new Vector2(0f, -170f),
    TemaUI.AzulBotao, Color.white, AbrirRanking);

CriarBotao(canvasGo.transform, "BotaoSair", "SAIR", new Vector2(0f, -255f),
    TemaUI.AzulBotao, Color.white, Sair);


        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            new GameObject("EventSystem",
                typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        }
    }


private void CriarCampoNome(Transform pai)
{
    GameObject objeto = new GameObject(
        "CampoNome",
        typeof(RectTransform),
        typeof(Image),
        typeof(TMP_InputField)
    );

    objeto.transform.SetParent(pai, false);

    RectTransform rect = objeto.GetComponent<RectTransform>();
    rect.sizeDelta = new Vector2(440, 65);
    rect.anchoredPosition = new Vector2(0, 35);

    Image fundo = objeto.GetComponent<Image>();
    fundo.color = new Color(0.9f, 0.94f, 1f);

    GameObject textoObj = new GameObject(
        "TextoNome", typeof(RectTransform),
        typeof(TextMeshProUGUI)
    );
    textoObj.transform.SetParent(objeto.transform, false);

    TextMeshProUGUI texto = textoObj.GetComponent<TextMeshProUGUI>();
    texto.fontSize = 28;
    texto.color = Color.black;
    texto.alignment = TextAlignmentOptions.MidlineLeft;

    RectTransform rt = texto.rectTransform;
    rt.anchorMin = Vector2.zero;
    rt.anchorMax = Vector2.one;
    rt.offsetMin = new Vector2(15, 0);
    rt.offsetMax = new Vector2(-15, 0);

    GameObject dicaObj = new GameObject(
        "Placeholder", typeof(RectTransform),
        typeof(TextMeshProUGUI)
    );
    dicaObj.transform.SetParent(objeto.transform, false);

    TextMeshProUGUI dica = dicaObj.GetComponent<TextMeshProUGUI>();
    dica.text = "Digite seu nome...";
    dica.fontSize = 28;
    dica.color = Color.gray;
    dica.alignment = TextAlignmentOptions.MidlineLeft;

    RectTransform dicaRect = dica.rectTransform;
    dicaRect.anchorMin = Vector2.zero;
    dicaRect.anchorMax = Vector2.one;
    dicaRect.offsetMin = new Vector2(15, 0);
    dicaRect.offsetMax = new Vector2(-15, 0);

    campoNome = objeto.GetComponent<TMP_InputField>();
    campoNome.textComponent = texto;
    campoNome.textViewport = rect;
    texto.raycastTarget = false;
    dica.raycastTarget = false;
    campoNome.placeholder = dica;
    campoNome.targetGraphic = fundo;
    campoNome.characterLimit = 18;
    campoNome.lineType = TMP_InputField.LineType.SingleLine;
    campoNome.text = PlayerPrefs.GetString("NomeJogador", "");
}


    private void CriarFundo(Transform pai)
    {
        GameObject fundo = new GameObject("Fundo", typeof(RectTransform), typeof(Image));
        fundo.transform.SetParent(pai, false);

        RectTransform rect = fundo.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image imagem = fundo.GetComponent<Image>();
        imagem.color = TemaUI.Fundo;
        imagem.raycastTarget = false;

        GameObject faixa = new GameObject("FaixaCentral", typeof(RectTransform), typeof(Image));
        faixa.transform.SetParent(pai, false);

        RectTransform faixaRect = faixa.GetComponent<RectTransform>();
        faixaRect.anchorMin = new Vector2(0.5f, 0.5f);
        faixaRect.anchorMax = new Vector2(0.5f, 0.5f);
        faixaRect.sizeDelta = new Vector2(980f, 620f);
        faixaRect.anchoredPosition = Vector2.zero;

        Image faixaImg = faixa.GetComponent<Image>();
        faixaImg.color = TemaUI.Painel;
        faixaImg.raycastTarget = false;
    }

    private TextMeshProUGUI CriarTitulo(Transform pai)
    {
        GameObject go = new GameObject("Titulo", typeof(RectTransform));
        go.transform.SetParent(pai, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(900f, 160f);
        rect.anchoredPosition = new Vector2(0f, 160f);

        TextMeshProUGUI texto = go.AddComponent<TextMeshProUGUI>();
        texto.text = "CHUTE MILIONÁRIO";
        texto.alignment = TextAlignmentOptions.Center;
        TemaUI.AplicarTexto(texto, TemaUI.Ouro, 72f, true);
        return texto;
    }

    private void CriarSubtitulo(Transform pai)
    {
        GameObject go = new GameObject("Subtitulo", typeof(RectTransform));
        go.transform.SetParent(pai, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(820f, 70f);
        rect.anchoredPosition = new Vector2(0f, 55f);

        TextMeshProUGUI texto = go.AddComponent<TextMeshProUGUI>();
        texto.text = "Acerte, acumule e chegue ao prêmio máximo";
        texto.alignment = TextAlignmentOptions.Center;
        TemaUI.AplicarTexto(texto, TemaUI.Subtitulo, 28f);

        texto.rectTransform.anchoredPosition += new Vector2(0f, 55f);

    }

    private void CriarBotao(Transform pai, string nome, string rotulo, Vector2 posicao,
        Color corFundo, Color corTexto, UnityEngine.Events.UnityAction aoClicar)
    {
        GameObject botaoGo = new GameObject(nome, typeof(RectTransform), typeof(Image), typeof(Button));
        botaoGo.transform.SetParent(pai, false);

        RectTransform rect = botaoGo.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(360f, 72f);
        rect.anchoredPosition = posicao;

        Button botao = botaoGo.GetComponent<Button>();
        botao.onClick.AddListener(aoClicar);

        GameObject textoGo = new GameObject("Texto", typeof(RectTransform));
        textoGo.transform.SetParent(botaoGo.transform, false);

        RectTransform textoRect = textoGo.GetComponent<RectTransform>();
        textoRect.anchorMin = Vector2.zero;
        textoRect.anchorMax = Vector2.one;
        textoRect.offsetMin = Vector2.zero;
        textoRect.offsetMax = Vector2.zero;

        TextMeshProUGUI texto = textoGo.AddComponent<TextMeshProUGUI>();
        texto.text = rotulo;

        TemaUI.AplicarBotao(botao, corFundo, corTexto, 40f);

texto.alignment = TextAlignmentOptions.Center;
texto.margin = Vector4.zero;

    }
}
