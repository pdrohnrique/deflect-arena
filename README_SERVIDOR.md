# Relay de rede do Deflect Arena

O relay encaminha pacotes UDP entre o cliente escolhido como host e um cliente remoto. A simulação da partida continua no cliente Host. A `ServerScene` não abre a arena e não contém câmera nem interface; os argumentos de execução abaixo evitam a janela e a inicialização gráfica.

## Gerar um build comum do servidor

No Unity, selecione a plataforma Standalone desejada. Na lista de cenas do build, deixe `Assets/Scenes/ServerScene.unity` como a única cena incluída e gere uma build comum. A cena contém apenas o relay, sem arena, câmera ou interface. Para gerar a build normal do jogo depois, volte a incluir `MainMenu` e `ArenaScene`.

## Iniciar o relay

Abra o executável gerado no terminal, passando os argumentos headless. Em Linux, ajuste o caminho/nome ao local escolhido no build:

```bash
./DeflectArenaServer.x86_64 -batchmode -nographics -logFile -
```

Em Windows, no PowerShell, a partir da pasta do projeto:

```powershell
./DeflectArenaServer.exe -batchmode -nographics -logFile -
```

O terminal deve informar que o relay está ouvindo na porta UDP 5001. Deixe esse processo aberto durante a partida.

## Conectar os jogadores

1. No computador que está rodando o relay, abra o build normal do jogo e escolha **Jogar como Host**. Esse botão conecta o jogo ao relay local (`127.0.0.1`).
2. No outro computador, abra o jogo, informe o IP do computador que está rodando o relay e escolha **Jogar como Cliente**.

O relay aceita uma partida com um Host e um Cliente. Os dois jogos ficam em espera até o relay confirmar que ambos se conectaram; se um desconectar, a partida pausa até ele voltar. Rode apenas um relay para cada partida. Em uma rede doméstica, o firewall do computador servidor deve permitir tráfego de entrada UDP na porta 5001.
