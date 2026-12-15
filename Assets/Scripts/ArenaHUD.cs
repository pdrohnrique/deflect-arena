using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class ArenaHUD : MonoBehaviour
{
    public TMP_Text Status, Score, Result; public Image EnergyFill; public GameObject EndPanel; public Button RematchButton;
    public Image[] P1Hearts, P2Hearts;
    void Update()
    {
        var n=ArenaNetwork.Instance; var g=ArenaGameManager.Instance; if(Status)Status.text=n?(n.Connected?"Round "+(g?g.Round:1):n.Status):"Conectando...";
        if(g&&Score)Score.text=$"{g.Score1}  —  {g.Score2}";
        var local=ArenaSession.IsHost?(g?g.P1:null):(g?g.P2:null);
        if(EnergyFill&&local){EnergyFill.fillAmount=local.Energy;EnergyFill.color=local.IsOverheated && Mathf.Sin(Time.unscaledTime*14)>0?Color.gray:Color.white;}
        if(g){SetHearts(P1Hearts,g.P1?g.P1.HP:3);SetHearts(P2Hearts,g.P2?g.P2.HP:3);}
        if(g&&EndPanel)EndPanel.SetActive(g.Score1>=2||g.Score2>=2);
        if(Result&&g)Result.text=g.Score1>=2?"MARK VENCEU!":"NATIVO VENCEU!";
        if(RematchButton)RematchButton.interactable=ArenaSession.IsHost;
    }
    static void SetHearts(Image[] hearts,int hp){if(hearts==null)return;for(int i=0;i<hearts.Length;i++)if(hearts[i])hearts[i].enabled=i<hp;}
}
