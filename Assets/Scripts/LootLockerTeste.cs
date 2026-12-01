
using UnityEngine;
using LootLocker.Requests;

public class LootLockerTeste : MonoBehaviour
{
    void Start()
    {
        Debug.Log("Conectando ao LootLocker...");

        LootLockerSDKManager.StartGuestSession(response =>
        {
            if (!response.success)
            {
                Debug.LogError(
                    "Erro no login: " + response.errorData
                );
                return;
            }

            Debug.Log("SUCESSO! Conectado ao LootLocker!");

            LootLockerSDKManager.SubmitScore(
                "",
                1000,
                "chute_milionario",
                envio =>
                {
                    if (envio.success)
                    {
                        Debug.Log(
                            "SUCESSO! 1000 pontos enviados ao ranking!"
                        );
                    }
                    else
                    {
                        Debug.LogError(
                            "Erro ao enviar pontos: " + envio.errorData
                        );
                    }
                }
            );
        });
    }
}
