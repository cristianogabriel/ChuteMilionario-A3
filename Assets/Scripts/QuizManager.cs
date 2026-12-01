using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using LootLocker.Requests;

public class QuizManager : MonoBehaviour
{
    [Header("Textos da tela")]
    public TMP_Text textoPergunta;
    public TMP_Text textoResultado;
    public TMP_Text textoTempo;

    [Header("Botões")]
    public Button[] botoesAlternativas;
    public Button botaoPular;
    public Button botaoParar;

    [Header("Cenas")]
    [SerializeField] private string nomeCenaMenu = "MenuInicial";
    [SerializeField] private string nomeCenaJogo = "chutemilionario4";

    // 14 prêmios, na ordem definida para o Chute Milionário.
    private readonly int[] premios =
    {
        1000, 2500, 5000, 10000, 20000, 40000, 50000,
        100000, 200000, 500000, 1000000, 2000000, 3000000, 5000000
    };

    private const float TempoPorPergunta = 20f;
    private const int LimiteDePulos = 5;
    private readonly CultureInfo culturaBrasil = new CultureInfo("pt-BR");

    private class Pergunta
    {
        public string texto;
        public string[] alternativas;
        public int correta;

        public Pergunta(string texto, string[] alternativas, int correta)
        {
            this.texto = texto;
            this.alternativas = alternativas;
            this.correta = correta;
        }
    }

    // Cada lista representa UMA fase. Uma pergunta não migra de fase.
    private List<Pergunta>[] bancosDePerguntas;
    private readonly List<int> indicesDisponiveis = new List<int>();
    private readonly int[] ordemDasAlternativas = new int[4];
    private Pergunta perguntaAtual;
    private int indiceDaFase = 0; // 0 = fase que vale R$ 1.000
    private int indiceCorretoNoQuadro = 0;
    private int pulosUsados = 0;
    private float tempoRestante;
    private bool partidaEncerrada = false;
    private RectTransform tituloFinalTransform;
    private float tempoAnimacaoFinal;

    void Start()
    {
        if (textoPergunta == null || textoResultado == null || textoTempo == null ||
            botaoPular == null || botaoParar == null ||
            botoesAlternativas == null || botoesAlternativas.Length != 4)
        {
            Debug.LogError("QuizManager: preencha os textos, os 4 botões, Pular e Parar no Inspector.");
            enabled = false;
            return;
        }

        for (int i = 0; i < 4; i++)
        {
            if (botoesAlternativas[i] == null ||
                botoesAlternativas[i].GetComponentInChildren<TMP_Text>() == null)
            {
                Debug.LogError("QuizManager: falta conectar um botão de resposta ou seu texto TMP.");
                enabled = false;
                return;
            }

            int indiceDaAlternativa = i;
            botoesAlternativas[i].onClick.AddListener(() => Responder(indiceDaAlternativa));
        }

        botaoPular.onClick.AddListener(PularPergunta);
        botaoParar.onClick.AddListener(PararJogo);

        AplicarTemaVisual();

        CriarBancosDePerguntas();
        IniciarFase(0);
    }

    private void AplicarTemaVisual()
    {
        // TextoResultado/Panel no centro cobriam os botões e engoliam o clique.
        textoResultado.raycastTarget = false;
        textoResultado.gameObject.SetActive(false);

        TemaUI.AplicarTexto(textoPergunta, TemaUI.TextoClaro, 44f, true);
        TemaUI.AplicarTexto(textoTempo, TemaUI.Ouro, 32f, true);

        for (int i = 0; i < botoesAlternativas.Length; i++)
            TemaUI.AplicarBotao(botoesAlternativas[i], TemaUI.Alternativa, TemaUI.TextoClaro, 36f);

        TemaUI.AplicarBotao(botaoPular, TemaUI.OuroBotao, Color.black, 32f);
        TemaUI.AplicarBotao(botaoParar, TemaUI.AzulBotao, Color.white, 32f);

        if (textoPergunta != null && textoPergunta.canvas != null)
        {
            Transform painelTransform = textoPergunta.canvas.transform.Find("Panel");
            if (painelTransform != null)
            {
                Image painelFundo = painelTransform.GetComponent<Image>();
                if (painelFundo != null)
                {
                    painelFundo.color = TemaUI.Painel;
                    painelFundo.raycastTarget = false;
                }
            }
        }
    }

    void Update()
    {
        if (tituloFinalTransform != null)
        {
            tempoAnimacaoFinal += Time.unscaledDeltaTime;
            float escala = 1f + Mathf.Sin(tempoAnimacaoFinal * 1.6f) * 0.018f;
            tituloFinalTransform.localScale = new Vector3(escala, escala, 1f);
        }

        if (partidaEncerrada || perguntaAtual == null) return;

        // O contador segue correndo mesmo que o jogo altere Time.timeScale.
        tempoRestante = Mathf.Max(0f, tempoRestante - Time.unscaledDeltaTime);
        textoTempo.text = "Tempo: " + Mathf.CeilToInt(tempoRestante) + "s";

        if (tempoRestante <= 0f)
        {
            EncerrarPartida("Tempo esgotado!", PremioSeErrar(), false);
        }
    }

    private void IniciarFase(int novaFase)
    {
        indiceDaFase = novaFase;
        indicesDisponiveis.Clear();

        for (int i = 0; i < bancosDePerguntas[indiceDaFase].Count; i++)
            indicesDisponiveis.Add(i);

        SortearPergunta();
    }

    private void SortearPergunta()
    {
        if (indicesDisponiveis.Count == 0)
        {
            Debug.LogError("Não há perguntas disponíveis nesta fase.");
            return;
        }

        int posicaoSorteada = UnityEngine.Random.Range(0, indicesDisponiveis.Count);
        int indicePergunta = indicesDisponiveis[posicaoSorteada];
        indicesDisponiveis.RemoveAt(posicaoSorteada);
        perguntaAtual = bancosDePerguntas[indiceDaFase][indicePergunta];

        textoPergunta.text = "Pergunta Valendo " + Dinheiro(premios[indiceDaFase]) +
                            "\n\n" + perguntaAtual.texto;
        if (textoResultado != null)
        {
            textoResultado.text = "";
            textoResultado.gameObject.SetActive(false);
        }
        tempoRestante = TempoPorPergunta;
        textoTempo.text = "Tempo: 20s";

        EmbaralharQuadroDeRespostas();

        botaoParar.interactable = true;
        AtualizarBotaoPular();
    }

    private void EmbaralharQuadroDeRespostas()
    {
        for (int i = 0; i < 4; i++)
            ordemDasAlternativas[i] = i;

        // Fisher-Yates: cada pergunta mostra as alternativas em ordem diferente.
        for (int i = 3; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            int temp = ordemDasAlternativas[i];
            ordemDasAlternativas[i] = ordemDasAlternativas[j];
            ordemDasAlternativas[j] = temp;
        }

        for (int i = 0; i < 4; i++)
        {
            int indiceOriginal = ordemDasAlternativas[i];
            botoesAlternativas[i].GetComponentInChildren<TMP_Text>().text =
                perguntaAtual.alternativas[indiceOriginal];
            botoesAlternativas[i].interactable = true;

            if (indiceOriginal == perguntaAtual.correta)
                indiceCorretoNoQuadro = i;
        }
    }

    private void Responder(int indiceDaAlternativa)
    {
        if (partidaEncerrada) return;

        if (indiceDaAlternativa != indiceCorretoNoQuadro)
        {
            EncerrarPartida("Resposta incorreta!", PremioSeErrar(), false);
            return;
        }

        // Acertou a última pergunta: prêmio máximo e vitória.
        if (indiceDaFase == premios.Length - 1)
        {
            EncerrarPartida("Você venceu o Chute Milionário!", premios[indiceDaFase], true);
            return;
        }

        // Acertou: passa para a próxima fase. Pulos usados NÃO reiniciam.
        IniciarFase(indiceDaFase + 1);
    }

    private void PularPergunta()
    {
        if (partidaEncerrada || pulosUsados >= LimiteDePulos ||
            indicesDisponiveis.Count == 0) return;

        pulosUsados++;
        // Sorteia outra pergunta da MESMA fase, sem repetir, e reinicia os 20s.
        SortearPergunta();
    }

    private void PararJogo()
    {
        if (partidaEncerrada) return;

        // Guarda o prêmio da última pergunta ACERTADA.
        int premioAoParar = indiceDaFase == 0 ? 0 : premios[indiceDaFase - 1];
        EncerrarPartida("Você decidiu parar!", premioAoParar, false);
    }

    private int PremioSeErrar()
    {
        // Errou na primeira ou segunda: R$ 0.
        // Da terceira em diante: prêmio de DUAS fases anteriores.
        return indiceDaFase < 2 ? 0 : premios[indiceDaFase - 2];
    }

    private void EncerrarPartida(string motivo, int premioFinal, bool vitoria)
    {
        if (partidaEncerrada) return;
        partidaEncerrada = true;

        OcultarInterfaceDeJogo();
        MostrarTelaFinal(motivo, premioFinal, vitoria);

        Debug.Log("Partida encerrada. Pontuação final: " + premioFinal);
        EnviarPontuacaoRanking(premioFinal);
    }



private void EnviarPontuacaoRanking(int pontos)
{
    if (pontos <= 0)
    {
        Debug.Log("Pontuação zero. Nenhum envio ao ranking.");
        return;
    }

    string nome = PlayerPrefs.GetString("NomeJogador", "Jogador").Trim();

    if (string.IsNullOrEmpty(nome)) 
        nome = "Jogador";

    string identificador = PlayerPrefs.GetString("LootLockerGuestId", "");

    Debug.Log("Enviando pontuação de: " + nome);

    LootLockerSDKManager.StartGuestSession(identificador, response =>
    {
        if (!response.success)
        {
            Debug.LogError("Erro ao conectar ao LootLocker: " + response.errorData);
            return;
        }

        // Guarda a identidade para as próximas partidas.
        if (!string.IsNullOrEmpty(response.player_identifier))
        {
            PlayerPrefs.SetString("LootLockerGuestId", response.player_identifier);
            PlayerPrefs.Save();
        }

        // Registra o nome antes de enviar a pontuação.
        LootLockerSDKManager.SetPlayerName(nome, respostaNome =>
        {
            if (!respostaNome.success)
            {
                Debug.LogError("Erro ao registrar nome: " + respostaNome.errorData);
                return;
            }

            Debug.Log("Nome registrado: " + nome);

            LootLockerSDKManager.SubmitScore(
                "",
                pontos,
                "chute_milionario",
                envio =>
                {
                    if (envio.success)
                    {
                        Debug.Log("SUCESSO! " + pontos +
                                  " pontos enviados por " + nome);
                    }
                    else
                    {
                        Debug.LogError("Erro ao enviar pontuação: " +
                                       envio.errorData);
                    }
                }
            );
        });
    });
}



    private void OcultarInterfaceDeJogo()
    {
        if (botoesAlternativas != null)
        {
            foreach (Button botao in botoesAlternativas)
            {
                if (botao != null)
                    botao.gameObject.SetActive(false);
            }
        }

        if (botaoPular != null)
            botaoPular.gameObject.SetActive(false);

        if (botaoParar != null)
            botaoParar.gameObject.SetActive(false);

        if (textoPergunta != null)
            textoPergunta.gameObject.SetActive(false);

        if (textoTempo != null)
            textoTempo.gameObject.SetActive(false);

        if (textoResultado != null)
            textoResultado.gameObject.SetActive(false);
    }

    private void MostrarTelaFinal(string motivo, int premioFinal, bool vitoria)
    {
        Transform canvasTransform = textoResultado != null && textoResultado.canvas != null
            ? textoResultado.canvas.transform
            : transform;

        bool parou = motivo.IndexOf("parar", StringComparison.OrdinalIgnoreCase) >= 0;
        string titulo = vitoria ? "VITÓRIA" : (parou ? "FIM DE JOGO" : "DERROTA");
        Color corTitulo = vitoria || parou ? TemaUI.Ouro : TemaUI.Derrota;

        GameObject tela = new GameObject("TelaFinal", typeof(RectTransform), typeof(Image));
        tela.transform.SetParent(canvasTransform, false);
        tela.transform.SetAsLastSibling();

        RectTransform telaRect = tela.GetComponent<RectTransform>();
        telaRect.anchorMin = Vector2.zero;
        telaRect.anchorMax = Vector2.one;
        telaRect.offsetMin = Vector2.zero;
        telaRect.offsetMax = Vector2.zero;

        Image fundo = tela.GetComponent<Image>();
        fundo.color = TemaUI.Fundo;
        fundo.raycastTarget = true;

        GameObject painel = new GameObject("PainelFinal", typeof(RectTransform), typeof(Image));
        painel.transform.SetParent(tela.transform, false);

        RectTransform painelRect = painel.GetComponent<RectTransform>();
        painelRect.anchorMin = new Vector2(0.5f, 0.5f);
        painelRect.anchorMax = new Vector2(0.5f, 0.5f);
        painelRect.sizeDelta = new Vector2(980f, 700f);
        painelRect.anchoredPosition = Vector2.zero;

        Image painelImg = painel.GetComponent<Image>();
        painelImg.color = TemaUI.Painel;
        painelImg.raycastTarget = false;

        tituloFinalTransform = CriarTextoUi(
            painel.transform, "TituloFinal", titulo,
            new Vector2(0f, 200f), new Vector2(900f, 120f),
            72, FontStyles.Bold, corTitulo).rectTransform;

        CriarTextoUi(
            painel.transform, "MotivoFinal", motivo,
            new Vector2(0f, 90f), new Vector2(820f, 70f),
            28, FontStyles.Normal, TemaUI.Subtitulo);

        CriarTextoUi(
            painel.transform, "PremioFinal", "Prêmio final: " + Dinheiro(premioFinal),
            new Vector2(0f, 10f), new Vector2(820f, 70f),
            36, FontStyles.Bold, TemaUI.Ouro);

        CriarBotaoUi(
            painel.transform, "BotaoJogarNovamente", "JOGAR NOVAMENTE",
            new Vector2(0f, -110f), TemaUI.OuroBotao, Color.black,
            () => SceneManager.LoadScene(nomeCenaJogo));

        CriarBotaoUi(
            painel.transform, "BotaoMenu", "MENU",
            new Vector2(0f, -230f), TemaUI.AzulBotao, Color.white,
            () => SceneManager.LoadScene(nomeCenaMenu));
    }

    private TextMeshProUGUI CriarTextoUi(Transform pai, string nome, string conteudo,
        Vector2 posicao, Vector2 tamanho, float fontSize, FontStyles estilo, Color cor)
    {
        GameObject go = new GameObject(nome, typeof(RectTransform));
        go.transform.SetParent(pai, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = tamanho;
        rect.anchoredPosition = posicao;

        TextMeshProUGUI texto = go.AddComponent<TextMeshProUGUI>();
        texto.text = conteudo;
        texto.fontSize = fontSize;
        texto.fontStyle = estilo;
        texto.alignment = TextAlignmentOptions.Center;
        texto.color = cor;
        texto.enableAutoSizing = true;
        texto.fontSizeMin = fontSize * 0.55f;
        texto.fontSizeMax = fontSize;
        texto.raycastTarget = false;
        return texto;
    }

    private void CriarBotaoUi(Transform pai, string nome, string rotulo, Vector2 posicao,
        Color corFundo, Color corTexto, UnityEngine.Events.UnityAction aoClicar)
    {
        GameObject botaoGo = new GameObject(nome, typeof(RectTransform), typeof(Image), typeof(Button));
        botaoGo.transform.SetParent(pai, false);

        RectTransform rect = botaoGo.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(420f, 90f);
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

        TemaUI.AplicarBotao(botao, corFundo, corTexto, 34f);
    }

    private void AtualizarBotaoPular()
    {
        botaoPular.interactable = !partidaEncerrada &&
                                 pulosUsados < LimiteDePulos &&
                                 indicesDisponiveis.Count > 0;

        TMP_Text texto = botaoPular.GetComponentInChildren<TMP_Text>();
        if (texto != null)
            texto.text = "Pular (" + (LimiteDePulos - pulosUsados) + ")";
    }

    private string Dinheiro(int valor)
    {
        return "R$ " + valor.ToString("N2", culturaBrasil);
    }

// CHUTE MILIONÁRIO — 280 perguntas, 20 por fase.
// Cole SOMENTE este método no lugar do método CriarBancosDePerguntas() existente.
// Mantém as estruturas Pergunta e bancosDePerguntas que já existem no QuizManager.
private void CriarBancosDePerguntas()
{
    bancosDePerguntas = new List<Pergunta>[14];

    // FASE 01 — pergunta valendo R$ 1.000,00 (20 perguntas)
    bancosDePerguntas[0] = new List<Pergunta>
    {
        new Pergunta("Quantos dias tem uma semana?", new[] { "6", "8", "5", "7" }, 3),
        new Pergunta("Quanto é 2 + 2?", new[] { "3", "4", "6", "5" }, 1),
        new Pergunta("Qual animal faz miau?", new[] { "Gato", "Cachorro", "Pato", "Vaca" }, 0),
        new Pergunta("Quantos meses tem um ano?", new[] { "12", "10", "11", "13" }, 0),
        new Pergunta("Quantas rodas tem uma bicicleta comum?", new[] { "3", "2", "1", "4" }, 1),
        new Pergunta("Qual é o primeiro mês do ano?", new[] { "Outubro", "Março", "Junho", "Janeiro" }, 3),
        new Pergunta("Quanto é 10 menos 5?", new[] { "6", "5", "4", "3" }, 1),
        new Pergunta("Qual é a cor do céu em um dia limpo?", new[] { "Verde", "Rosa", "Azul", "Marrom" }, 2),
        new Pergunta("Qual objeto usamos para escrever?", new[] { "Prato", "Lápis", "Sapato", "Garfo" }, 1),
        new Pergunta("Qual destes alimentos é uma fruta?", new[] { "Banana", "Batata", "Alface", "Cenoura" }, 0),
        new Pergunta("Qual número vem depois do 9?", new[] { "7", "11", "10", "8" }, 2),
        new Pergunta("Qual é o contrário de quente?", new[] { "Frio", "Morno", "Grande", "Alto" }, 0),
        new Pergunta("Qual animal costuma latir?", new[] { "Borboleta", "Peixe", "Gato", "Cachorro" }, 3),
        new Pergunta("Quanto é 3 + 2?", new[] { "5", "7", "6", "4" }, 0),
        new Pergunta("Quantos lados tem um triângulo?", new[] { "4", "3", "5", "6" }, 1),
        new Pergunta("Qual é a estrela do Sistema Solar?", new[] { "Terra", "Lua", "Sol", "Marte" }, 2),
        new Pergunta("Qual objeto indica as horas?", new[] { "Copo", "Relógio", "Borracha", "Tesoura" }, 1),
        new Pergunta("Qual destes animais bota ovos?", new[] { "Cachorro", "Galinha", "Gato", "Vaca" }, 1),
        new Pergunta("Qual destes é um meio de transporte?", new[] { "Sofá", "Mesa", "Cadeira", "Carro" }, 3),
        new Pergunta("Quantas mãos uma pessoa normalmente tem?", new[] { "4", "3", "2", "1" }, 2),
    };

    // FASE 02 — pergunta valendo R$ 2.500,00 (20 perguntas)
    bancosDePerguntas[1] = new List<Pergunta>
    {
        new Pergunta("Qual é a capital do Brasil?", new[] { "Salvador", "Brasília", "Rio de Janeiro", "São Paulo" }, 1),
        new Pergunta("Quantos minutos tem uma hora?", new[] { "60", "45", "100", "30" }, 0),
        new Pergunta("Quanto é 7 vezes 6?", new[] { "36", "48", "54", "42" }, 3),
        new Pergunta("Qual instrumento mede a temperatura?", new[] { "Relógio", "Régua", "Bússola", "Termômetro" }, 3),
        new Pergunta("Qual planeta é conhecido como planeta vermelho?", new[] { "Saturno", "Vênus", "Marte", "Júpiter" }, 2),
        new Pergunta("Quantos segundos tem um minuto?", new[] { "100", "30", "60", "90" }, 2),
        new Pergunta("Qual oceano banha a costa leste do Brasil?", new[] { "Índico", "Ártico", "Pacífico", "Atlântico" }, 3),
        new Pergunta("Qual é o resultado de 15 + 5?", new[] { "10", "20", "25", "15" }, 1),
        new Pergunta("Em qual continente fica o Brasil?", new[] { "América do Sul", "África", "Europa", "Ásia" }, 0),
        new Pergunta("Que esporte usa uma cesta e uma bola?", new[] { "Golfe", "Vôlei", "Tênis", "Basquete" }, 3),
        new Pergunta("Qual animal passa por metamorfose e vira borboleta?", new[] { "Minhoca", "Formiga", "Aranha", "Lagarta" }, 3),
        new Pergunta("Qual figura possui quatro lados iguais e ângulos retos?", new[] { "Triângulo", "Círculo", "Quadrado", "Pentágono" }, 2),
        new Pergunta("Qual destes países tem o português como idioma oficial?", new[] { "México", "Alemanha", "Japão", "Portugal" }, 3),
        new Pergunta("Quanto é metade de 100?", new[] { "50", "25", "75", "40" }, 0),
        new Pergunta("Qual é o satélite natural da Terra?", new[] { "Lua", "Marte", "Vênus", "Sol" }, 0),
        new Pergunta("Qual destes órgãos bombeia sangue?", new[] { "Coração", "Pulmão", "Estômago", "Rim" }, 0),
        new Pergunta("Qual personagem é conhecido por usar uma capa vermelha e voar?", new[] { "Superman", "Flash", "Batman", "Homem-Aranha" }, 0),
        new Pergunta("Quantos jogadores de um time entram em campo no futebol?", new[] { "5", "7", "11", "9" }, 2),
        new Pergunta("Qual estação vem depois do verão?", new[] { "Outono", "Verão", "Primavera", "Inverno" }, 0),
        new Pergunta("Qual material é atraído por um ímã comum?", new[] { "Plástico", "Madeira", "Vidro", "Ferro" }, 3),
    };

    // FASE 03 — pergunta valendo R$ 5.000,00 (20 perguntas)
    bancosDePerguntas[2] = new List<Pergunta>
    {
        new Pergunta("Quanto é 12 vezes 8?", new[] { "108", "96", "86", "112" }, 1),
        new Pergunta("Qual é a capital da Argentina?", new[] { "Lima", "Buenos Aires", "Santiago", "Montevidéu" }, 1),
        new Pergunta("Qual é o maior planeta do Sistema Solar?", new[] { "Júpiter", "Terra", "Marte", "Mercúrio" }, 0),
        new Pergunta("Em qual país fica a Torre Eiffel?", new[] { "Espanha", "Alemanha", "França", "Itália" }, 2),
        new Pergunta("Quantos graus tem um ângulo reto?", new[] { "60", "45", "90", "180" }, 2),
        new Pergunta("Quem pintou a Mona Lisa?", new[] { "Pablo Picasso", "Michelangelo", "Leonardo da Vinci", "Vincent van Gogh" }, 2),
        new Pergunta("Qual é o nome do processo em que plantas produzem alimento com luz?", new[] { "Fotossíntese", "Fermentação", "Evaporação", "Respiração" }, 0),
        new Pergunta("Quanto é 9 ao quadrado?", new[] { "18", "81", "72", "99" }, 1),
        new Pergunta("Qual gás é essencial à respiração humana?", new[] { "Neônio", "Hélio", "Hidrogênio", "Oxigênio" }, 3),
        new Pergunta("Em qual esporte o jogador faz um saque por cima da rede?", new[] { "Natação", "Atletismo", "Boxe", "Vôlei" }, 3),
        new Pergunta("Em qual continente fica o Egito?", new[] { "Oceania", "África", "Europa", "Ásia" }, 1),
        new Pergunta("Qual é o idioma oficial da Espanha?", new[] { "Espanhol", "Italiano", "Inglês", "Alemão" }, 0),
        new Pergunta("Quantos lados tem um hexágono?", new[] { "7", "5", "8", "6" }, 3),
        new Pergunta("Qual instrumento tem teclas brancas e pretas?", new[] { "Piano", "Flauta", "Tambor", "Violino" }, 0),
        new Pergunta("Qual desses números é primo?", new[] { "13", "21", "12", "15" }, 0),
        new Pergunta("Quem escreveu O Pequeno Príncipe?", new[] { "Monteiro Lobato", "Jules Verne", "Antoine de Saint-Exupéry", "Victor Hugo" }, 2),
        new Pergunta("Qual é o resultado de 144 dividido por 12?", new[] { "10", "12", "16", "14" }, 1),
        new Pergunta("Qual país sediou a Copa do Mundo masculina de 2014?", new[] { "Brasil", "África do Sul", "Rússia", "Alemanha" }, 0),
        new Pergunta("Qual é a moeda oficial do Japão?", new[] { "Euro", "Won", "Iene", "Peso" }, 2),
        new Pergunta("Qual órgão do corpo filtra o sangue e produz urina?", new[] { "Rim", "Coração", "Pulmão", "Fígado" }, 0),
    };

    // FASE 04 — pergunta valendo R$ 10.000,00 (20 perguntas)
    bancosDePerguntas[3] = new List<Pergunta>
    {
        new Pergunta("Em que ano o Brasil declarou sua independência?", new[] { "1808", "1500", "1889", "1822" }, 3),
        new Pergunta("Qual é a capital do Canadá?", new[] { "Ottawa", "Vancouver", "Toronto", "Montreal" }, 0),
        new Pergunta("Quem escreveu Romeu e Julieta?", new[] { "Oscar Wilde", "William Shakespeare", "Charles Dickens", "Jane Austen" }, 1),
        new Pergunta("Qual é a fórmula química da água?", new[] { "O2", "H2O", "NaCl", "CO2" }, 1),
        new Pergunta("Qual rio atravessa a cidade de Paris?", new[] { "Sena", "Danúbio", "Tibre", "Tâmisa" }, 0),
        new Pergunta("Quem foi o primeiro homem a pisar na Lua?", new[] { "Buzz Aldrin", "Alan Shepard", "Neil Armstrong", "Yuri Gagarin" }, 2),
        new Pergunta("Qual é o número romano para 50?", new[] { "D", "X", "C", "L" }, 3),
        new Pergunta("Quantos estados tem o Brasil?", new[] { "26", "25", "24", "27" }, 0),
        new Pergunta("Qual é a capital de Minas Gerais?", new[] { "Juiz de Fora", "Belo Horizonte", "Ouro Preto", "Uberlândia" }, 1),
        new Pergunta("Qual é o resultado de 3 elevado à quarta potência?", new[] { "81", "64", "12", "27" }, 0),
        new Pergunta("Qual filme apresenta um dinossauro chamado T. rex em um parque temático?", new[] { "Matrix", "Titanic", "Jurassic Park", "Avatar" }, 2),
        new Pergunta("Qual planeta possui anéis bem visíveis?", new[] { "Vênus", "Mercúrio", "Marte", "Saturno" }, 3),
        new Pergunta("Quem escreveu Sítio do Picapau Amarelo?", new[] { "Graciliano Ramos", "Cecília Meireles", "Machado de Assis", "Monteiro Lobato" }, 3),
        new Pergunta("Qual é a unidade de medida da corrente elétrica?", new[] { "Watt", "Ohm", "Volt", "Ampere" }, 3),
        new Pergunta("Qual seleção venceu a Copa do Mundo masculina de 2002?", new[] { "França", "Alemanha", "Itália", "Brasil" }, 3),
        new Pergunta("Qual é a capital da Itália?", new[] { "Nápoles", "Roma", "Veneza", "Milão" }, 1),
        new Pergunta("Qual é o menor número par positivo?", new[] { "1", "4", "2", "0" }, 2),
        new Pergunta("Qual destes esportes utiliza uma raquete e uma peteca?", new[] { "Basquete", "Polo aquático", "Badminton", "Rúgbi" }, 2),
        new Pergunta("Em que século ocorreu o ano de 1900?", new[] { "Século XX", "Século XIX", "Século XVIII", "Século XXI" }, 1),
        new Pergunta("Qual é a função principal dos glóbulos vermelhos?", new[] { "Produzir bile", "Transportar oxigênio", "Digerir alimentos", "Armazenar cálcio" }, 1),
    };

    // FASE 05 — pergunta valendo R$ 20.000,00 (20 perguntas)
    bancosDePerguntas[4] = new List<Pergunta>
    {
        new Pergunta("Qual é o símbolo químico do ouro?", new[] { "Ag", "Au", "O", "Fe" }, 1),
        new Pergunta("Quem foi o primeiro presidente do Brasil?", new[] { "Dom Pedro II", "Juscelino Kubitschek", "Deodoro da Fonseca", "Getúlio Vargas" }, 2),
        new Pergunta("Qual país tem como capital Lisboa?", new[] { "Angola", "Portugal", "Espanha", "Moçambique" }, 1),
        new Pergunta("Quanto vale a raiz quadrada de 225?", new[] { "15", "13", "12", "25" }, 0),
        new Pergunta("Qual autor criou o detetive Sherlock Holmes?", new[] { "Edgar Allan Poe", "Agatha Christie", "Arthur Conan Doyle", "J. R. R. Tolkien" }, 2),
        new Pergunta("Qual órgão é responsável pela produção de insulina?", new[] { "Estômago", "Baço", "Pâncreas", "Pulmão" }, 2),
        new Pergunta("Qual é a capital do Chile?", new[] { "Santiago", "Valparaíso", "Antofagasta", "Concepción" }, 0),
        new Pergunta("Em que ano caiu o Muro de Berlim?", new[] { "1969", "1989", "1999", "1979" }, 1),
        new Pergunta("Que cineasta dirigiu o filme Titanic, de 1997?", new[] { "Christopher Nolan", "Ridley Scott", "James Cameron", "Steven Spielberg" }, 2),
        new Pergunta("Qual é o resultado de 25% de 200?", new[] { "75", "100", "25", "50" }, 3),
        new Pergunta("Qual elemento químico tem o símbolo Na?", new[] { "Sódio", "Nitrogênio", "Neônio", "Níquel" }, 0),
        new Pergunta("Em qual cidade nasceram os Jogos Olímpicos da Antiguidade?", new[] { "Atenas", "Esparta", "Olímpia", "Corinto" }, 2),
        new Pergunta("Qual é o maior osso do corpo humano?", new[] { "Tíbia", "Fêmur", "Rádio", "Úmero" }, 1),
        new Pergunta("Quem escreveu Capitães da Areia?", new[] { "Clarice Lispector", "João Cabral de Melo Neto", "Jorge Amado", "Carlos Drummond de Andrade" }, 2),
        new Pergunta("Qual é o valor de 7 ao cubo?", new[] { "49", "147", "407", "343" }, 3),
        new Pergunta("Qual mar fica entre a Europa e o norte da África?", new[] { "Negro", "Vermelho", "Mediterrâneo", "Báltico" }, 2),
        new Pergunta("Qual país ganhou a primeira Copa do Mundo masculina, em 1930?", new[] { "Itália", "Argentina", "Uruguai", "Brasil" }, 2),
        new Pergunta("Qual escala ficou conhecida por medir a magnitude de terremotos?", new[] { "Beaufort", "Mohs", "Richter", "Celsius" }, 2),
        new Pergunta("Qual é o nome do triângulo com três lados iguais?", new[] { "Equilátero", "Retângulo", "Escaleno", "Isósceles" }, 0),
        new Pergunta("Qual artista pintou A Noite Estrelada?", new[] { "Vincent van Gogh", "Salvador Dalí", "Paul Cézanne", "Claude Monet" }, 0),
    };

    // FASE 06 — pergunta valendo R$ 40.000,00 (20 perguntas)
    bancosDePerguntas[5] = new List<Pergunta>
    {
        new Pergunta("Quem escreveu Dom Casmurro?", new[] { "Aluísio Azevedo", "Machado de Assis", "José de Alencar", "Lima Barreto" }, 1),
        new Pergunta("Qual é a capital da Nova Zelândia?", new[] { "Christchurch", "Auckland", "Wellington", "Dunedin" }, 2),
        new Pergunta("Qual foi a civilização que construiu Machu Picchu?", new[] { "Asteca", "Romana", "Maia", "Inca" }, 3),
        new Pergunta("Qual gás corresponde à maior parte do ar seco da Terra?", new[] { "Oxigênio", "Argônio", "Dióxido de carbono", "Nitrogênio" }, 3),
        new Pergunta("Qual é a soma dos ângulos internos de um quadrilátero?", new[] { "360 graus", "540 graus", "180 graus", "270 graus" }, 0),
        new Pergunta("Quem compôs a Nona Sinfonia?", new[] { "Mozart", "Chopin", "Ludwig van Beethoven", "Bach" }, 2),
        new Pergunta("Qual brasileira ganhou o primeiro ouro olímpico individual feminino do país?", new[] { "Daiane dos Santos", "Marta", "Maurren Maggi", "Rebeca Andrade" }, 2),
        new Pergunta("Qual estreito separa Espanha e Marrocos?", new[] { "Ormuz", "Magalhães", "Gibraltar", "Bering" }, 2),
        new Pergunta("Qual é o símbolo químico do potássio?", new[] { "Po", "K", "Pt", "P" }, 1),
        new Pergunta("Em que ano terminou a Segunda Guerra Mundial?", new[] { "1950", "1945", "1939", "1942" }, 1),
        new Pergunta("Qual é o menor país do mundo em área?", new[] { "Mônaco", "Liechtenstein", "San Marino", "Vaticano" }, 3),
        new Pergunta("Em qual romance aparece o personagem Jean Valjean?", new[] { "O Conde de Monte Cristo", "Os Miseráveis", "O Processo", "Madame Bovary" }, 1),
        new Pergunta("Qual o resultado de 2 elevado à décima potência?", new[] { "1000", "512", "1024", "2048" }, 2),
        new Pergunta("Qual é a capital da Colômbia?", new[] { "Cali", "Medellín", "Cartagena", "Bogotá" }, 3),
        new Pergunta("Quem dirigiu o filme Psicose, de 1960?", new[] { "Francis Ford Coppola", "Stanley Kubrick", "Orson Welles", "Alfred Hitchcock" }, 3),
        new Pergunta("Qual é o nome do pigmento verde das plantas?", new[] { "Melanina", "Clorofila", "Hemoglobina", "Queratina" }, 1),
        new Pergunta("Qual seleção venceu a Copa do Mundo masculina de 2010?", new[] { "Itália", "Holanda", "Alemanha", "Espanha" }, 3),
        new Pergunta("Qual é a unidade de resistência elétrica no SI?", new[] { "Ohm", "Tesla", "Joule", "Pascal" }, 0),
        new Pergunta("Quem escreveu O Cortiço?", new[] { "Machado de Assis", "Raul Pompeia", "Aluísio Azevedo", "José de Alencar" }, 2),
        new Pergunta("Qual é o principal minério para obter alumínio?", new[] { "Galena", "Calcita", "Hematita", "Bauxita" }, 3),
    };

    // FASE 07 — pergunta valendo R$ 50.000,00 (20 perguntas)
    bancosDePerguntas[6] = new List<Pergunta>
    {
        new Pergunta("Qual é a capital da Austrália?", new[] { "Sydney", "Canberra", "Perth", "Melbourne" }, 1),
        new Pergunta("Quem escreveu A Hora da Estrela?", new[] { "Lygia Fagundes Telles", "Cecília Meireles", "Rachel de Queiroz", "Clarice Lispector" }, 3),
        new Pergunta("Qual ano marcou o início da Revolução Francesa?", new[] { "1848", "1776", "1815", "1789" }, 3),
        new Pergunta("Qual é a camada mais externa da Terra sólida?", new[] { "Núcleo externo", "Núcleo interno", "Manto", "Crosta" }, 3),
        new Pergunta("Qual é a capital da Turquia?", new[] { "Ancara", "Antália", "Istambul", "Izmir" }, 0),
        new Pergunta("Qual físico formulou as três leis clássicas do movimento?", new[] { "Isaac Newton", "Niels Bohr", "Albert Einstein", "Galileu Galilei" }, 0),
        new Pergunta("Qual seleção venceu a Copa do Mundo masculina de 1998?", new[] { "França", "Brasil", "Alemanha", "Argentina" }, 0),
        new Pergunta("Quem escreveu A Divina Comédia?", new[] { "Petrarca", "Boccaccio", "Dante Alighieri", "Maquiavel" }, 2),
        new Pergunta("Qual é o símbolo químico do chumbo?", new[] { "Ch", "Pb", "Cd", "Cu" }, 1),
        new Pergunta("Quem foi o primeiro imperador romano?", new[] { "Nero", "Trajano", "Augusto", "Júlio César" }, 2),
        new Pergunta("Qual é a unidade SI de pressão?", new[] { "Newton", "Pascal", "Volt", "Joule" }, 1),
        new Pergunta("Que navegador português chegou à Índia por mar em 1498?", new[] { "Bartolomeu Dias", "Pedro Álvares Cabral", "Vasco da Gama", "Fernão de Magalhães" }, 2),
        new Pergunta("Qual é a capital do Vietnã?", new[] { "Da Nang", "Hanói", "Ho Chi Minh", "Hue" }, 1),
        new Pergunta("Quem pintou Guernica?", new[] { "Pablo Picasso", "Francisco Goya", "Joan Miró", "Diego Velázquez" }, 0),
        new Pergunta("Qual é a raiz cúbica de 729?", new[] { "9", "8", "7", "11" }, 0),
        new Pergunta("Qual é a língua original de Dom Quixote?", new[] { "Espanhol", "Francês", "Português", "Italiano" }, 0),
        new Pergunta("Em qual cidade ocorreram os primeiros Jogos Olímpicos modernos, em 1896?", new[] { "Paris", "Roma", "Londres", "Atenas" }, 3),
        new Pergunta("Qual organela é conhecida pela produção de ATP na respiração celular?", new[] { "Complexo de Golgi", "Ribossomo", "Lisossomo", "Mitocôndria" }, 3),
        new Pergunta("Em qual cidade fica a sede do governo federal suíço?", new[] { "Lausanne", "Zurique", "Berna", "Genebra" }, 2),
        new Pergunta("Quem dirigiu o filme 2001: Uma Odisseia no Espaço?", new[] { "George Lucas", "Martin Scorsese", "Alfred Hitchcock", "Stanley Kubrick" }, 3),
    };

    // FASE 08 — pergunta valendo R$ 100.000,00 (20 perguntas)
    bancosDePerguntas[7] = new List<Pergunta>
    {
        new Pergunta("Qual tratado de 1919 impôs condições de paz à Alemanha?", new[] { "Tratado de Tordesilhas", "Tratado de Paris de 1763", "Tratado de Versalhes", "Tratado de Utrecht" }, 2),
        new Pergunta("Quem publicou uma teoria heliocêntrica em 1543?", new[] { "Isaac Newton", "Tycho Brahe", "Johannes Kepler", "Nicolau Copérnico" }, 3),
        new Pergunta("Em que ano ocorreu a Revolução dos Cravos em Portugal?", new[] { "1974", "1964", "1984", "1994" }, 0),
        new Pergunta("Quem compôs a peça orquestral Boléro?", new[] { "Erik Satie", "Maurice Ravel", "Camille Saint-Saëns", "Claude Debussy" }, 1),
        new Pergunta("Qual é a capital da Mongólia?", new[] { "Ulan Bator", "Tashkent", "Bisqueque", "Astana" }, 0),
        new Pergunta("Qual isótopo do carbono é usado em datação arqueológica?", new[] { "Carbono-12", "Carbono-14", "Carbono-11", "Carbono-13" }, 1),
        new Pergunta("Qual é a fórmula do ácido sulfúrico?", new[] { "HCl", "H2CO3", "HNO3", "H2SO4" }, 3),
        new Pergunta("Quem escreveu Cem Anos de Solidão?", new[] { "Jorge Luis Borges", "Isabel Allende", "Gabriel García Márquez", "Mario Vargas Llosa" }, 2),
        new Pergunta("Qual é o maior deserto quente do mundo?", new[] { "Gobi", "Saara", "Kalahari", "Atacama" }, 1),
        new Pergunta("De quem é o famoso Último Teorema, demonstrado em 1994?", new[] { "Pierre de Fermat", "Blaise Pascal", "Leonhard Euler", "René Descartes" }, 0),
        new Pergunta("Quem dirigiu Cidadão Kane?", new[] { "Howard Hawks", "John Ford", "Billy Wilder", "Orson Welles" }, 3),
        new Pergunta("Qual escritor criou o personagem Raskólnikov?", new[] { "Liev Tolstói", "Anton Tchékhov", "Ivan Turguêniev", "Fiódor Dostoiévski" }, 3),
        new Pergunta("Qual jogador de basquete ficou conhecido como Air Jordan?", new[] { "Michael Jordan", "Kobe Bryant", "Magic Johnson", "Larry Bird" }, 0),
        new Pergunta("Qual é o número atômico do ferro?", new[] { "30", "26", "24", "28" }, 1),
        new Pergunta("Qual país sediou a Copa do Mundo masculina de 1986?", new[] { "Itália", "Argentina", "Estados Unidos", "México" }, 3),
        new Pergunta("Qual é o maior rio da Europa em extensão?", new[] { "Sena", "Volga", "Reno", "Danúbio" }, 1),
        new Pergunta("Em qual país fica a cidade histórica de Timbuktu?", new[] { "Níger", "Chade", "Mali", "Sudão" }, 2),
        new Pergunta("Qual é o número atômico do carbono?", new[] { "12", "6", "14", "8" }, 1),
        new Pergunta("Qual missão levou os primeiros humanos à superfície da Lua?", new[] { "Apollo 11", "Apollo 13", "Gemini 4", "Apollo 8" }, 0),
        new Pergunta("Qual é o estilo arquitetônico predominante em Notre-Dame de Paris?", new[] { "Barroco", "Neoclássico", "Românico", "Gótico" }, 3),
    };

    // FASE 09 — pergunta valendo R$ 200.000,00 (20 perguntas)
    bancosDePerguntas[8] = new List<Pergunta>
    {
        new Pergunta("Qual é a maior lua de Saturno?", new[] { "Europa", "Titã", "Ganimedes", "Encélado" }, 1),
        new Pergunta("Em que ano foi selada a Magna Carta inglesa?", new[] { "1215", "1492", "1314", "1066" }, 0),
        new Pergunta("Quem descobriu a penicilina em 1928?", new[] { "Alexander Fleming", "Louis Pasteur", "Joseph Lister", "Robert Koch" }, 0),
        new Pergunta("Qual naturalista propôs a seleção natural independentemente de Darwin?", new[] { "Alfred Russel Wallace", "Carl Linnaeus", "Jean-Baptiste Lamarck", "Gregor Mendel" }, 0),
        new Pergunta("Em qual país fica a antiga cidade de Petra?", new[] { "Síria", "Líbano", "Jordânia", "Egito" }, 2),
        new Pergunta("Quem escreveu Grande Sertão: Veredas?", new[] { "Jorge Amado", "João Guimarães Rosa", "Érico Veríssimo", "Graciliano Ramos" }, 1),
        new Pergunta("Quais reinos assinaram o Tratado de Tordesilhas?", new[] { "Portugal e Castela", "França e Inglaterra", "Portugal e França", "Castela e Aragão" }, 0),
        new Pergunta("Qual elemento químico tem símbolo Sn?", new[] { "Estanho", "Selênio", "Estrôncio", "Antimônio" }, 0),
        new Pergunta("Qual é a fórmula química da amônia?", new[] { "NO2", "CH4", "H2S", "NH3" }, 3),
        new Pergunta("Qual é a capital do Quênia?", new[] { "Dar es Salaam", "Kampala", "Nairóbi", "Mombaça" }, 2),
        new Pergunta("Quem escreveu Crime e Castigo?", new[] { "Nikolai Gógol", "Fiódor Dostoiévski", "Boris Pasternak", "Liev Tolstói" }, 1),
        new Pergunta("Qual país venceu o primeiro Mundial masculino de basquete, em 1950?", new[] { "Estados Unidos", "Argentina", "Uruguai", "Brasil" }, 1),
        new Pergunta("Que enzima da saliva inicia a digestão do amido?", new[] { "Lipase gástrica", "Pepsina", "Tripsina", "Amilase" }, 3),
        new Pergunta("Quem compôs As Quatro Estações?", new[] { "Joseph Haydn", "Antonio Vivaldi", "Franz Schubert", "Georg Friedrich Händel" }, 1),
        new Pergunta("Em qual país fica o templo Angkor Wat?", new[] { "Camboja", "Vietnã", "Laos", "Tailândia" }, 0),
        new Pergunta("Quantos vértices possui um icosaedro regular?", new[] { "12", "30", "20", "8" }, 0),
        new Pergunta("Em qual oceano fica a Fossa das Marianas?", new[] { "Ártico", "Índico", "Pacífico", "Atlântico" }, 2),
        new Pergunta("Quem escreveu A Metamorfose, de 1915?", new[] { "Franz Kafka", "Thomas Mann", "Hermann Hesse", "Rainer Maria Rilke" }, 0),
        new Pergunta("Qual físico formulou o princípio da incerteza?", new[] { "Enrico Fermi", "Werner Heisenberg", "Erwin Schrödinger", "Max Planck" }, 1),
        new Pergunta("Em qual cidade ficava uma famosa biblioteca da Antiguidade?", new[] { "Pérgamo", "Antioquia", "Cartago", "Alexandria" }, 3),
    };

    // FASE 10 — pergunta valendo R$ 500.000,00 (20 perguntas)
    bancosDePerguntas[9] = new List<Pergunta>
    {
        new Pergunta("Qual elemento químico tem número atômico 74?", new[] { "Rênio", "Ósmio", "Tântalo", "Tungstênio" }, 3),
        new Pergunta("Em que ano terminou o Congresso de Viena?", new[] { "1822", "1848", "1815", "1804" }, 2),
        new Pergunta("Quem escreveu O Nome da Rosa?", new[] { "Umberto Eco", "Italo Calvino", "Alberto Moravia", "Primo Levi" }, 0),
        new Pergunta("Qual cidade foi a capital imperial do Japão antes de Tóquio?", new[] { "Quioto", "Osaka", "Nara", "Hiroshima" }, 0),
        new Pergunta("Que mineralogista criou a escala de dureza dos minerais?", new[] { "James Hutton", "Friedrich Mohs", "Alfred Wegener", "Charles Lyell" }, 1),
        new Pergunta("Qual dinastia governou a China de 1368 a 1644?", new[] { "Tang", "Han", "Ming", "Qing" }, 2),
        new Pergunta("Qual grandeza física é medida em teslas?", new[] { "Resistência elétrica", "Pressão", "Indução magnética", "Capacitância" }, 2),
        new Pergunta("Em que ano Constantinopla foi conquistada pelos otomanos?", new[] { "1415", "1517", "1453", "1492" }, 2),
        new Pergunta("Quem pintou A Persistência da Memória?", new[] { "René Magritte", "Max Ernst", "Paul Klee", "Salvador Dalí" }, 3),
        new Pergunta("Quem dirigiu o filme japonês Rashomon?", new[] { "Hayao Miyazaki", "Yasujirō Ozu", "Akira Kurosawa", "Kenji Mizoguchi" }, 2),
        new Pergunta("Em qual país nasceu Chimamanda Ngozi Adichie?", new[] { "Nigéria", "Senegal", "Quênia", "Gana" }, 0),
        new Pergunta("Qual é a maior lua do Sistema Solar?", new[] { "Calisto", "Io", "Ganimedes", "Titã" }, 2),
        new Pergunta("Quem descobriu o elemento rádio junto com Marie Curie?", new[] { "Pierre Curie", "Ernest Rutherford", "Henri Becquerel", "Louis Pasteur" }, 0),
        new Pergunta("Em qual país fica o monte Kilimanjaro?", new[] { "Tanzânia", "Quênia", "Uganda", "Etiópia" }, 0),
        new Pergunta("Qual é a unidade SI de capacitância?", new[] { "Farad", "Henry", "Tesla", "Weber" }, 0),
        new Pergunta("Quem compôs a ópera A Flauta Mágica?", new[] { "Wolfgang Amadeus Mozart", "Giuseppe Verdi", "Giacomo Puccini", "Richard Wagner" }, 0),
        new Pergunta("Em que ano foi promulgada a Constituição brasileira pós-Estado Novo?", new[] { "1934", "1988", "1946", "1967" }, 2),
        new Pergunta("Quem publicou o Manifesto Surrealista em 1924?", new[] { "Marcel Duchamp", "Guillaume Apollinaire", "André Breton", "Tristan Tzara" }, 2),
        new Pergunta("Qual geômetra escreveu a obra Elementos?", new[] { "Apolônio de Perga", "Euclides", "Arquimedes", "Eratóstenes" }, 1),
        new Pergunta("Em qual cidade ocorreu a Conferência Afro-Asiática de 1955?", new[] { "Jacarta", "Nova Délhi", "Bandung", "Cairo" }, 2),
    };

    // FASE 11 — pergunta valendo R$ 1.000.000,00 (20 perguntas)
    bancosDePerguntas[10] = new List<Pergunta>
    {
        new Pergunta("Quem escreveu O Homem sem Qualidades?", new[] { "Franz Werfel", "Robert Musil", "Hermann Broch", "Stefan Zweig" }, 1),
        new Pergunta("Qual é a capital do Butão?", new[] { "Daca", "Lhasa", "Katmandu", "Thimphu" }, 3),
        new Pergunta("Quem explicou o efeito fotoelétrico em um artigo de 1905?", new[] { "Max Born", "Paul Dirac", "Niels Bohr", "Albert Einstein" }, 3),
        new Pergunta("Qual mineral é formado principalmente por SiO2?", new[] { "Halita", "Quartzo", "Calcita", "Gipsita" }, 1),
        new Pergunta("Qual é a unidade SI de fluxo luminoso?", new[] { "Candela", "Lux", "Lúmen", "Nit" }, 2),
        new Pergunta("Quem escreveu a peça Fausto?", new[] { "Heinrich Heine", "Johann Wolfgang von Goethe", "Friedrich Schiller", "Bertolt Brecht" }, 1),
        new Pergunta("Qual dinastia governou a China até 1912?", new[] { "Qing", "Yuan", "Ming", "Song" }, 0),
        new Pergunta("Quem identificou o elétron em 1897?", new[] { "James Chadwick", "Max Planck", "Ernest Rutherford", "J. J. Thomson" }, 3),
        new Pergunta("Qual estrela variável dá nome à classe das Cefeidas clássicas?", new[] { "Delta Cephei", "Sirius", "Betelgeuse", "Polaris" }, 0),
        new Pergunta("Qual filósofo escreveu Ser e Tempo?", new[] { "Karl Jaspers", "Martin Heidegger", "Jean-Paul Sartre", "Edmund Husserl" }, 1),
        new Pergunta("Quem compôs a ópera Carmen?", new[] { "Georges Bizet", "Hector Berlioz", "Jules Massenet", "Claude Debussy" }, 0),
        new Pergunta("Qual é a capital de Burkina Faso?", new[] { "Bamaco", "Ouagadougou", "Niamey", "Lomé" }, 1),
        new Pergunta("Em que ano ocorreu a Batalha de Hastings?", new[] { "1154", "1215", "1066", "1099" }, 2),
        new Pergunta("Qual filme mudo de 1927 foi dirigido por Fritz Lang?", new[] { "Metrópolis", "Tempos Modernos", "Nosferatu", "O Gabinete do Dr. Caligari" }, 0),
        new Pergunta("Qual unidade corresponde à irradiância no SI?", new[] { "Volt por metro", "Pascal por metro", "Watt por metro quadrado", "Joule por segundo" }, 2),
        new Pergunta("Quem recebeu os Nobéis de Física de 1903 e Química de 1911?", new[] { "Lise Meitner", "Marie Curie", "Dorothy Hodgkin", "Irène Joliot-Curie" }, 1),
        new Pergunta("Qual atleta ganhou quatro ouros no atletismo em Berlim, 1936?", new[] { "Emil Zátopek", "Carl Lewis", "Paavo Nurmi", "Jesse Owens" }, 3),
        new Pergunta("Qual escritor criou o personagem Leopold Bloom?", new[] { "James Joyce", "Oscar Wilde", "George Bernard Shaw", "Samuel Beckett" }, 0),
        new Pergunta("Qual foi o primeiro satélite artificial da Terra?", new[] { "Vostok 1", "Luna 2", "Explorer 1", "Sputnik 1" }, 3),
        new Pergunta("Qual matemático foi autor da obra Arithmetica?", new[] { "Euclides", "Hipátia", "Diofanto", "Arquimedes" }, 2),
    };

    // FASE 12 — pergunta valendo R$ 2.000.000,00 (20 perguntas)
    bancosDePerguntas[11] = new List<Pergunta>
    {
        new Pergunta("Em que ano ocorreu a Batalha de Lepanto?", new[] { "1517", "1571", "1605", "1492" }, 1),
        new Pergunta("Qual paz de 1648 encerrou a Guerra dos Trinta Anos?", new[] { "Paz de Amiens", "Paz de Vestfália", "Paz de Utrecht", "Paz de Augsburgo" }, 1),
        new Pergunta("Qual físico formulou o princípio da exclusão?", new[] { "Enrico Fermi", "Richard Feynman", "Louis de Broglie", "Wolfgang Pauli" }, 3),
        new Pergunta("Qual é o símbolo químico do háfnio?", new[] { "Hf", "Hg", "Ho", "Hs" }, 0),
        new Pergunta("Quem escreveu O Deserto dos Tártaros?", new[] { "Italo Svevo", "Giorgio Bassani", "Dino Buzzati", "Cesare Pavese" }, 2),
        new Pergunta("Que físico propôs um modelo atômico com níveis de energia em 1913?", new[] { "Max Planck", "Erwin Schrödinger", "Paul Dirac", "Niels Bohr" }, 3),
        new Pergunta("Qual é o lago mais profundo do mundo?", new[] { "Baikal", "Tanganica", "Vitória", "Titicaca" }, 0),
        new Pergunta("Qual filósofa escreveu A Condição Humana?", new[] { "Simone Weil", "Judith Butler", "Edith Stein", "Hannah Arendt" }, 3),
        new Pergunta("Qual império utilizou Ctesifonte como capital?", new[] { "Sassânida", "Inca", "Mongol", "Bizantino" }, 0),
        new Pergunta("Qual mineral é o principal minério do mercúrio?", new[] { "Galena", "Cinábrio", "Hematita", "Pirita" }, 1),
        new Pergunta("Quem escreveu O Som e a Fúria?", new[] { "John Steinbeck", "William Faulkner", "Ernest Hemingway", "F. Scott Fitzgerald" }, 1),
        new Pergunta("Quem compôs Gymnopédie nº 1?", new[] { "Erik Satie", "Francis Poulenc", "Maurice Ravel", "Claude Debussy" }, 0),
        new Pergunta("Qual é a capital do Laos?", new[] { "Hanói", "Phnom Penh", "Vientiane", "Luang Prabang" }, 2),
        new Pergunta("Em que batalha Napoleão sofreu sua derrota final em 1815?", new[] { "Waterloo", "Austerlitz", "Jena", "Borodino" }, 0),
        new Pergunta("Qual termo designa átomos com igual número de nêutrons?", new[] { "Isômeros", "Isótonos", "Isótopos", "Isóbaros" }, 1),
        new Pergunta("De qual país era o diretor Ingmar Bergman?", new[] { "Finlândia", "Suécia", "Noruega", "Dinamarca" }, 1),
        new Pergunta("Quem demonstrou o Último Teorema de Fermat na década de 1990?", new[] { "Terence Tao", "John Nash", "Andrew Wiles", "Grigori Perelman" }, 2),
        new Pergunta("Qual é o principal ácido presente no vinagre?", new[] { "Ácido lático", "Ácido cítrico", "Ácido sulfúrico", "Ácido acético" }, 3),
        new Pergunta("Qual navio transportou Charles Darwin em sua viagem científica?", new[] { "HMS Endeavour", "HMS Challenger", "HMS Victory", "HMS Beagle" }, 3),
        new Pergunta("Quem foi o MVP das Finais da NBA em 1980?", new[] { "Kareem Abdul-Jabbar", "Julius Erving", "Larry Bird", "Magic Johnson" }, 3),
    };

    // FASE 13 — pergunta valendo R$ 3.000.000,00 (20 perguntas)
    bancosDePerguntas[12] = new List<Pergunta>
    {
        new Pergunta("Quem identificou o háfnio junto com Dirk Coster?", new[] { "George de Hevesy", "Glenn Seaborg", "Henry Moseley", "Niels Bohr" }, 0),
        new Pergunta("Quem propôs o nome quark para os constituintes dos hádrons?", new[] { "George Zweig", "Richard Feynman", "Paul Dirac", "Murray Gell-Mann" }, 3),
        new Pergunta("Qual astrônoma organizou a classificação espectral Harvard das estrelas?", new[] { "Jocelyn Bell Burnell", "Cecilia Payne-Gaposchkin", "Annie Jump Cannon", "Henrietta Leavitt" }, 2),
        new Pergunta("Qual é a capital da União das Comores?", new[] { "Victoria", "Mamoudzou", "Moroni", "Antananarivo" }, 2),
        new Pergunta("Quem formulou o experimento mental do quarto chinês?", new[] { "Daniel Dennett", "John Searle", "Hilary Putnam", "John Rawls" }, 1),
        new Pergunta("Quem formulou a conjectura topológica que leva seu nome em 1904?", new[] { "Bernhard Riemann", "Felix Klein", "David Hilbert", "Henri Poincaré" }, 3),
        new Pergunta("Quem demonstrou a conjectura de Poincaré no século XXI?", new[] { "Alexander Grothendieck", "John Nash", "Grigori Perelman", "Andrew Wiles" }, 2),
        new Pergunta("Quem compôs a ópera Wozzeck?", new[] { "Arnold Schoenberg", "Paul Hindemith", "Alban Berg", "Anton Webern" }, 2),
        new Pergunta("Quem escreveu Tractatus Logico-Philosophicus?", new[] { "Gottlob Frege", "Bertrand Russell", "Rudolf Carnap", "Ludwig Wittgenstein" }, 3),
        new Pergunta("Qual elemento tem número atômico 72?", new[] { "Zircônio", "Tântalo", "Rênio", "Háfnio" }, 3),
        new Pergunta("Quem propôs a deriva continental em 1912?", new[] { "Harry Hess", "Charles Lyell", "Alfred Wegener", "James Hutton" }, 2),
        new Pergunta("Qual é a capital da Eritreia?", new[] { "Adis Abeba", "Asmara", "Djibuti", "Cartum" }, 1),
        new Pergunta("Quem criou o personagem literário Zeno Cosini?", new[] { "Luigi Pirandello", "Cesare Pavese", "Italo Svevo", "Alberto Moravia" }, 2),
        new Pergunta("Quem propôs a teoria da dissociação eletrolítica?", new[] { "Wilhelm Ostwald", "Walther Nernst", "Fritz Haber", "Svante Arrhenius" }, 3),
        new Pergunta("Quem chegou primeiro ao Polo Sul geográfico em 1911?", new[] { "Roald Amundsen", "Fridtjof Nansen", "Ernest Shackleton", "Robert Falcon Scott" }, 0),
        new Pergunta("Quem escreveu o poema A Terra Desolada?", new[] { "T. S. Eliot", "Ezra Pound", "Dylan Thomas", "W. B. Yeats" }, 0),
        new Pergunta("Quem pintou O Casamento dos Arnolfini?", new[] { "Hieronymus Bosch", "Jan van Eyck", "Pieter Bruegel", "Albrecht Dürer" }, 1),
        new Pergunta("Quem descobriu a radiação cósmica de fundo junto com Arno Penzias?", new[] { "Robert Wilson", "Edwin Hubble", "Fred Hoyle", "George Gamow" }, 0),
        new Pergunta("Quem dirigiu o filme japonês Contos da Lua Vaga, de 1953?", new[] { "Akira Kurosawa", "Kenji Mizoguchi", "Yasujirō Ozu", "Nagisa Oshima" }, 1),
        new Pergunta("Qual físico teorizou o méson, em 1935, para explicar a força nuclear?", new[] { "Julian Schwinger", "Sin-Itiro Tomonaga", "Chien-Shiung Wu", "Hideki Yukawa" }, 3),
    };

    // FASE 14 — pergunta valendo R$ 5.000.000,00 (20 perguntas)
    bancosDePerguntas[13] = new List<Pergunta>
    {
        new Pergunta("Quem formulou a lei das proporções recíprocas?", new[] { "Jeremias Benjamin Richter", "John Dalton", "Antoine Lavoisier", "Joseph Proust" }, 0),
        new Pergunta("Quem formulou a regra das fases na termodinâmica?", new[] { "Sadi Carnot", "Ludwig Boltzmann", "Josiah Willard Gibbs", "Rudolf Clausius" }, 2),
        new Pergunta("Quem provou a impossibilidade da solução geral por radicais da equação de 5º grau?", new[] { "Évariste Galois", "Joseph Fourier", "Niels Henrik Abel", "Augustin Cauchy" }, 2),
        new Pergunta("Quem mediu a paralaxe estelar de 61 Cygni em 1838?", new[] { "Johannes Kepler", "Edmond Halley", "Wilhelm Olbers", "Friedrich Bessel" }, 3),
        new Pergunta("Quem escreveu Disquisitiones Arithmeticae?", new[] { "Carl Friedrich Gauss", "Pierre de Fermat", "Joseph-Louis Lagrange", "Leonhard Euler" }, 0),
        new Pergunta("Quem propôs o modelo dos quarks em 1964 independentemente de Gell-Mann?", new[] { "Sheldon Glashow", "Steven Weinberg", "George Zweig", "Abdus Salam" }, 2),
        new Pergunta("Quem observou o pósitron em raios cósmicos em 1932?", new[] { "James Chadwick", "Paul Dirac", "Carl D. Anderson", "Ernest Lawrence" }, 2),
        new Pergunta("Quem isolou o flúor em 1886?", new[] { "Henri Moissan", "William Ramsay", "Dmitri Mendeleev", "Humphry Davy" }, 0),
        new Pergunta("De quem são as aulas reunidas no Curso de Linguística Geral?", new[] { "Ferdinand de Saussure", "Roman Jakobson", "Leonard Bloomfield", "Noam Chomsky" }, 0),
        new Pergunta("Quem desenvolveu a teoria dos conjuntos transfinitos?", new[] { "Georg Cantor", "Kurt Gödel", "David Hilbert", "Ernst Zermelo" }, 0),
        new Pergunta("Quem escreveu O Jogo da Amarelinha?", new[] { "Ernesto Sábato", "Juan Rulfo", "Julio Cortázar", "Jorge Luis Borges" }, 2),
        new Pergunta("Quem compôs Quarteto para o Fim dos Tempos?", new[] { "Olivier Messiaen", "Pierre Boulez", "Igor Stravinsky", "Claude Debussy" }, 0),
        new Pergunta("Quem dirigiu A Paixão de Joana d'Arc, filme de 1928?", new[] { "Jean Renoir", "Carl Theodor Dreyer", "Abel Gance", "F. W. Murnau" }, 1),
        new Pergunta("Quem descobriu o criptônio com William Ramsay em 1898?", new[] { "John William Strutt", "Morris Travers", "Henry Cavendish", "Robert Boyle" }, 1),
        new Pergunta("Quem formulou a equação relativística do elétron publicada em 1928?", new[] { "Wolfgang Pauli", "Werner Heisenberg", "Paul Dirac", "Erwin Schrödinger" }, 2),
        new Pergunta("Qual filósofo escreveu O Ser e o Nada?", new[] { "Jean-Paul Sartre", "Albert Camus", "Maurice Merleau-Ponty", "Martin Heidegger" }, 0),
        new Pergunta("Qual lua de Netuno foi descoberta por William Lassell em 1846?", new[] { "Proteu", "Tritão", "Nereida", "Larissa" }, 1),
        new Pergunta("Qual bactéria causa a peste bubônica?", new[] { "Vibrio cholerae", "Bacillus anthracis", "Clostridium tetani", "Yersinia pestis" }, 3),
        new Pergunta("Quem compôs a ópera O Castelo do Barba-Azul?", new[] { "Alban Berg", "Zoltán Kodály", "Béla Bartók", "Leoš Janáček" }, 2),
        new Pergunta("Quem descobriu a supercondutividade em mercúrio em 1911?", new[] { "Lev Landau", "Heike Kamerlingh Onnes", "Walther Meissner", "John Bardeen" }, 1),
    };
} 
} 