# Simple FPS Counter

[![Versão](https://img.shields.io/github/v/release/fiassink/SimpleFPSCounter?label=release&color=brightgreen&logo=github)](https://github.com/fiassink/SimpleFPSCounter/releases/latest)
[![Windows 10 e 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)](https://github.com/fiassink/SimpleFPSCounter#distribuição-e-execução)
[![.NET 8](https://img.shields.io/badge/.NET-8-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![FPS: PresentMon / ETW](https://img.shields.io/badge/FPS-PresentMon%20%2F%20ETW-4cce80)](https://github.com/GameTechDev/PresentMon)

Overlay para Windows 10/11 com ícone na bandeja. Em uma instalação nova aparece somente o FPS, no canto superior esquerdo do monitor principal; arraste o overlay ou use F11 para mudar sua posição, que será lembrada nas próximas execuções. Clique duas vezes no ícone ou use **Configurar** para escolher as métricas ou restaurar **Somente FPS**. Na primeira execução desta versão, a antiga configuração padrão com todas as métricas é convertida para somente FPS; seleções personalizadas são preservadas. Depois disso, suas escolhas são sempre salvas. Use **Encerrar** para sair. A configuração fica em `%LOCALAPPDATA%\SimpleFPSCounter\settings.json`. Com todas as métricas desmarcadas o overlay fica oculto até que alguma seja selecionada.

## Download

[Baixar SimpleFPSCounter 1.0.0 para Windows x64](https://github.com/fiassink/SimpleFPSCounter/releases/download/v1.0.0/SimpleFPSCounter.exe). O executável é autônomo e não requer instalação do .NET.

## Atalhos globais

| Atalho | Ação |
| --- | --- |
| F9 | Capturar o monitor da janela em primeiro plano |
| F10 | Mostrar ou ocultar o overlay |
| F11 | Mover para o próximo canto da área de trabalho do monitor atual |
| Ctrl+F10 | Encerrar o aplicativo |

O F11 percorre os cantos em sentido horário e salva a posição; também funciona com o overlay oculto. Se outro aplicativo já estiver usando um atalho, o Windows pode impedir seu registro: o Simple FPS Counter avisará na inicialização. Libere o atalho e reinicie o aplicativo para tentar novamente; os comandos da bandeja continuam disponíveis.

## Capturas de tela

Com o jogo em primeiro plano, pressione **F9** ou clique no botão de câmera no overlay. As imagens PNG são salvas na pasta **Imagens** do usuário, mesmo quando ela estiver redirecionada, por exemplo, para o OneDrive. A captura contém a imagem visível do monitor, inclusive outros overlays e janelas que estejam sobre o jogo. Jogos em tela cheia exclusiva ou com conteúdo protegido podem não permitir a captura pelo Windows; prefira janela sem bordas.

## Distribuição e execução

Distribua somente `dist\SimpleFPSCounter.exe`: ele inclui o runtime .NET e o PresentMon e não exige instalar o .NET nem baixar arquivos para executar. Requer Windows 10/11 x64. Na primeira execução, o PresentMon incluído é verificado e extraído em `%LOCALAPPDATA%\SimpleFPSCounter\components`; o runtime também pode extrair componentes nativos no diretório temporário do usuário. Essas pastas precisam permitir gravação e execução.

Se a captura ETW falhar por permissão, execute o programa como administrador ou configure o acesso conforme as [instruções do PresentMon](https://github.com/GameTechDev/PresentMon#user-access-denied). Em **Configurar**, o caminho do PresentMon é opcional; deixe-o vazio ou selecione **Usar incluído**. Caminhos personalizados são mantidos; uma configuração antiga que aponte para o PresentMon 2.4.1 oficial, ou para um arquivo ausente com esse nome, passa a usar a cópia incluída. O aplicativo não substitui um arquivo extraído cujo hash seja diferente: nesse caso, verifique e remova manualmente o arquivo indicado antes de iniciar novamente.

### Compilar

1. Instale o SDK .NET 8 no computador de desenvolvimento.
2. Coloque o executável **console x64** [PresentMon 2.4.1 oficial](https://github.com/GameTechDev/PresentMon/releases/download/v2.4.1/PresentMon-2.4.1-x64.exe) na raiz do projeto. SHA-256 exigido: `D74183E7AE630F72CD3690BE0373ECBFDC6CBB86578148AAB8FA2A7166068F34`. A compilação verifica o hash antes de incluí-lo.
3. Execute `dotnet publish -c Release -p:PublishProfile=Standalone`. O resultado é `dist\SimpleFPSCounter.exe`, com .NET 8.0.32 incluído.

O perfil fixa a versão do runtime para corresponder aos avisos de licença incluídos. Ao atualizar o runtime, atualize também os arquivos de licença e avisos em `third_party` conforme o pacote distribuído.

Para executar os testes dos cálculos e da leitura CSV: `dotnet run --project .\tests\MetricsTests.csproj -c Release`.
Para também testar captura real, com alguma janela gráfica atualizando: `dotnet run --project .\tests\MetricsTests.csproj -c Release -- --presentmon .\PresentMon-2.4.1-x64.exe`.
Para testar migração, layout, extração e sensores do Windows: `dotnet run --project .\tests\ui\UiTests.csproj -c Release -- --component --hardware`.
Para também validar a captura com uma janela de teste e o registro de F9: acrescente `--screen --hotkeys`. O teste exibe brevemente uma pequena janela e registra os atalhos enquanto executa.

## Como interpretar

- O aplicativo monitora o processo da janela em primeiro plano e a primeira swap chain observada. Jogos com renderização em outro processo ou várias swap chains podem não ser detectados corretamente. A leitura é externa, sem injeção no jogo.
- O FPS e frame time usam `MsBetweenDisplayChange`: intervalos entre imagens efetivamente exibidas conforme o PresentMon, não a taxa de atualização do monitor. O FPS atual é calculado sobre os quadros recebidos no último segundo. Sem quadros recentes, aparece `—`.
- Mínimo e máximo são os valores do FPS atual amostrados a cada segundo durante os últimos 60 segundos. O 1% low é 1000 dividido pela média do 1% mais lento dos intervalos dos últimos 60 segundos. Os valores são reiniciados ao mudar de processo.
- O gráfico mostra os últimos 120 intervalos; laranja identifica possíveis engasgos quando o intervalo excede tanto 50 ms como o dobro da mediana desses intervalos. É um indicador heurístico, não um diagnóstico.
- Se o PresentMon identificar quadros gerados, o FPS maior continua sendo o total exibido e aparece **FG** junto de **FPS do jogo**, calculado como a proporção de quadros classificados como `Application` no intervalo. O valor é aproximado (marcado com `~`): o PresentMon 2.4.1 também classifica quadros não identificados e repetidos como `Application`. Se houver tipos desconhecidos ou nenhum quadro de jogo reconhecido, o FPS do jogo aparece como `—`. FG só é detectado com instrumentação compatível; ausência do indicador não prova que esteja desligado, e não há garantia de suporte a DLSS/FSR. A opção de tipos mostra as contagens reconhecidas no último segundo.
- Os dados de CPU, RAM, GPU e VRAM vêm de APIs e contadores do Windows, sem driver de terceiros. CPU e RAM são globais; GPU é o motor mais ocupado (somando seus processos), e VRAM é o maior uso dedicado entre os adaptadores. Em sistemas com várias GPUs eles podem não corresponder ao jogo. VRAM é mostrada em MiB e RAM em GiB. Os contadores podem estar indisponíveis em alguns computadores. Temperaturas e VRAM total não são fornecidas por essas APIs e aparecem como `—`.
- Jogos em janela ou tela cheia sem bordas são os mais compatíveis. O overlay pode não aparecer em tela cheia exclusiva. Anti-cheat ou políticas do sistema podem bloquear a captura. Outros overlays também podem tomar o foco.

## Dependências

O PresentMon incluído é distribuído sob licença MIT. As licenças e avisos do PresentMon e do runtime .NET incluídos no executável podem ser consultados em **Licenças...** no menu da bandeja. A antiga biblioteca LibreHardwareMonitor foi removida porque sua versão anterior extraía o driver WinRing0, identificado pelo Microsoft Defender como vulnerável. Não é necessário criar exclusões no antivírus. O executável do contador não possui assinatura digital; mensagens de reputação ou de editor desconhecido são distintas da detecção desse driver.
