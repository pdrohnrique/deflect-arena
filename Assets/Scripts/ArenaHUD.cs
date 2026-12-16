using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class ArenaHUD : MonoBehaviour
{
    public TMP_Text Status, Score, Result; public Image[] EnergyBlocks; public GameObject EndPanel; public Button RematchButton;
    public Image[] P1Hearts, P2Hearts;
    void Update()
    {
        var n=ArenaNetwork.Instance; var g=ArenaGameManager.Instance;
        if(Status)Status.text=g&&g.OfflineTestMode?"TREINO LOCAL — "+(g.OfflineControlledPlayer?g.OfflineControlledPlayer.name:"MARK")+" (ESPAÇO TROCA)":n?(n.MatchReady?"Round "+(g?g.Round:1):n.Status):"Conectando...";
        if(g&&Score)Score.text=$"{g.Score1}  —  {g.Score2}";
        var local=g&&g.OfflineTestMode?g.OfflineControlledPlayer:ArenaSession.IsHost?(g?g.P1:null):(g?g.P2:null);
        if(EnergyBlocks!=null&&EnergyBlocks.Length>0&&local)
        {
            var root=EnergyBlocks[0]?EnergyBlocks[0].transform.parent as RectTransform:null;
            if(root&&root.name=="blocos")root=root.parent as RectTransform;
            if(root){var position=root.anchoredPosition;position.x=local.PlayerIndex==1?-185:185;root.anchoredPosition=position;}
        }
        if(EnergyBlocks!=null&&local){int count=local.Energy<=0.0001f?0:Mathf.CeilToInt(local.Energy*EnergyBlocks.Length);bool overheated=local.IsOverheated;bool flash=overheated&&Mathf.Sin(Time.unscaledTime*14)>0;for(int i=0;i<EnergyBlocks.Length;i++)if(EnergyBlocks[i]){EnergyBlocks[i].enabled=overheated?flash:i<count;EnergyBlocks[i].color=Color.white;}}
        if(g){SetHearts(P1Hearts,g.P1?g.P1.HP:3);SetHearts(P2Hearts,g.P2?g.P2.HP:3);}
        if(g&&EndPanel)EndPanel.SetActive(g.Score1>=2||g.Score2>=2);
        if(Result&&g)Result.text=g.Score1>=2?"MARK VENCEU!":"NATIVO VENCEU!";
        if(RematchButton)RematchButton.interactable=(g&&g.OfflineTestMode)||(g&&n&&n.MatchReady&&ArenaSession.IsHost);
    }
    static void SetHearts(Image[] hearts,int hp){if(hearts==null)return;for(int i=0;i<hearts.Length;i++)if(hearts[i])hearts[i].enabled=i<hp;}
}
