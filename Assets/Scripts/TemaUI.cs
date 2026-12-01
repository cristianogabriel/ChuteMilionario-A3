using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class TemaUI
{
    public static readonly Color Fundo = new Color(0.04f, 0.08f, 0.16f, 1f);
    public static readonly Color Painel = new Color(0.07f, 0.14f, 0.26f, 0.96f);
    public static readonly Color Ouro = new Color(1f, 0.84f, 0.25f, 1f);
    public static readonly Color OuroBotao = new Color(0.85f, 0.65f, 0.12f, 1f);
    public static readonly Color AzulBotao = new Color(0.12f, 0.2f, 0.32f, 1f);
    public static readonly Color Alternativa = new Color(0.10f, 0.18f, 0.34f, 1f);
    public static readonly Color TextoClaro = new Color(0.92f, 0.95f, 1f, 1f);
    public static readonly Color Subtitulo = new Color(0.82f, 0.88f, 0.95f, 1f);
    public static readonly Color Derrota = new Color(1f, 0.42f, 0.42f, 1f);

    public static void AplicarBotao(Button botao, Color corFundo, Color corTexto, float fontSize = 34f)
    {
        if (botao == null) return;

        Image imagem = botao.GetComponent<Image>();
        if (imagem != null)
            imagem.color = corFundo;

        ColorBlock cores = botao.colors;
        cores.normalColor = Color.white;
        cores.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
        cores.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        cores.selectedColor = cores.highlightedColor;
        cores.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.55f);
        botao.colors = cores;

        TMP_Text texto = botao.GetComponentInChildren<TMP_Text>(true);
        if (texto == null) return;

        texto.color = corTexto;
        texto.fontStyle = FontStyles.Bold;
        texto.alignment = TextAlignmentOptions.Center;
        texto.enableAutoSizing = true;
        texto.fontSizeMin = fontSize * 0.55f;
        texto.fontSizeMax = fontSize;
        texto.raycastTarget = false;
    }

    public static void AplicarTexto(TMP_Text texto, Color cor, float fontSizeMax, bool negrito = false)
    {
        if (texto == null) return;

        texto.color = cor;
        texto.fontStyle = negrito ? FontStyles.Bold : FontStyles.Normal;
        texto.enableAutoSizing = true;
        texto.fontSizeMin = fontSizeMax * 0.5f;
        texto.fontSizeMax = fontSizeMax;
        texto.raycastTarget = false;
    }
}
