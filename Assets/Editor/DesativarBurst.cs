using UnityEditor;
using Unity.Burst;

[InitializeOnLoad]
public static class DesativarBurst
{
    static DesativarBurst()
    {
        // Evita o Burst gerar/carregar DLLs JIT bloqueadas pelo Windows Defender.
        // Este jogo (quiz/UI) nao depende de Burst.
        if (BurstCompiler.Options.EnableBurstCompilation)
        {
            BurstCompiler.Options.EnableBurstCompilation = false;
            UnityEngine.Debug.Log("Burst desativado neste projeto para evitar bloqueio do Windows Defender.");
        }
    }
}
