# Course Downloader Capture (Chrome / Edge)

## Instalação de desenvolvimento
Somente em navegador/dispositivo onde a instalação seja autorizada. Abra chrome://extensions ou edge://extensions, habilite o modo de desenvolvedor se permitido e escolha Carregar sem compactação. Selecione extensions/course-downloader-capture. Não altere políticas corporativas para instalar.

## Uso
1. Abra a aula de um conteúdo cujo download você tem autorização. Na extensão, preencha o curso, confirme a autorização e clique Iniciar nesta aba. Conceda somente as origens necessárias. Se a playlist é servida por outro domínio autorizado, informe sua origem no campo adicional antes de iniciar.
2. O monitoramento observa respostas HTTP(S) normais com caminho .m3u8 na aba escolhida. Não extrai cookies, chaves DRM ou credenciais, não visita aulas automaticamente e não baixa vídeos.
3. O título é sugerido pelo h1 ou título da página. O módulo não filtra a captura: tenta ler o texto de [data-module-title] ou do seletor CSS opcional informado. Se não houver identificação, use o módulo padrão ou edite a linha. Não há adaptador específico de plataforma; a ordem inicial é a ordem de identificação, não necessariamente a ordem curricular. Revise variantes, títulos e ordem.
4. Pause para revisar; marque as aulas desejadas. Exportar JSON preserva módulo individual e duração quando disponível. TXT preserva título e URL, não os módulos. Os registros permanecem na sessão do navegador até limpar ou encerrar. URLs podem conter tokens; não compartilhe os arquivos.
5. No Studio, aba Extensão, importe o arquivo ou receba pela caixa de entrada.

## Native Messaging (opcional)
Com a extensão instalada e autorizada, copie seu ID de 32 caracteres na tela de extensões. Na raiz do projeto, após publicar o Studio single-file:
```powershell
.\scripts\register-native-host.ps1 -ExtensionId ID_DA_EXTENSAO -Browser Edge
```
Use Chrome se for o navegador escolhido. O script registra o host para o usuário atual, apontando para o executável estável; não requer instalação como administrador, mas pode ser bloqueado por política. Não execute se não autorizado. O ID precisa corresponder à extensão real. Após clicar Enviar ao Studio, abra a aba Extensão, clique Atualizar caixa de entrada, selecione a mensagem, confira e confirme a importação. A caixa de entrada usa DPAPI do usuário Windows, limite de 100 mensagens e 500 aulas por mensagem. A importação não inicia downloads automaticamente. Para remover o registro, exclua somente a entrada com nome com.coursestudio.capture em HKCU/Software/Google/Chrome/NativeMessagingHosts ou HKCU/Software/Microsoft/Edge/NativeMessagingHosts, conforme o navegador, se autorizado.
Se a comunicação direta não funcionar, use a exportação JSON. Não foram testados navegadores reais nem registro em máquina corporativa nesta etapa.
Referência: https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging


## Diagnóstico (0.1.1)
A captura começa somente após Iniciar nesta aba. Reproduza ou recarregue uma aula autorizada; requisições anteriores ao início não são registradas. A página e os domínios do player e da mídia precisam ter permissões concedidas pelo navegador. Informe origens adicionais autorizadas separadas por ponto e vírgula quando necessário; a extensão não solicita acesso global automaticamente. O status mostra as origens da sessão. O teste de conexão (ping) não precisa de aulas e não cria mensagens. O dropdown Listas recebidas mostra apenas lotes já enviados; quando vazio fica desabilitado. A caixa de entrada se atualiza a cada três segundos enquanto visível. Após atualizar a extensão local, recarregue-a em edge://extensions ou chrome://extensions.


## Inspeção de origens (0.1.2)
Após marcar a autorização, clique Detectar origens da mídia. O diagnóstico consulta elementos de mídia, iframes e referências M3U8 da Resource Timing API nos documentos acessíveis. Ele retorna apenas origens e contagens, não URLs completas, tokens, conteúdo de blobs ou chaves. Marque exclusivamente as origens autorizadas sugeridas e clique Iniciar nesta aba para solicitar permissões específicas ao navegador. Se um iframe não estiver acessível, a inspeção usa o documento principal e informa a limitação; não contorna a política de mesma origem. Referências já carregadas podem aparecer no diagnóstico, mas não são importadas automaticamente. A captura continua baseada em respostas de rede observáveis após o início da sessão e exige permissão para o destino e iniciador. Requisições em cache de memória podem não gerar eventos. Use conteúdo de teste próprio/autorizado. Nenhuma origem ou permissão global é adicionada automaticamente. O diagnóstico não confirma que o conteúdo pode ser baixado.


## Diagnóstico avançado de frames e rede (0.1.3)
Recarregue a extensão e abra a página de teste autorizada. O botão Detectar origens da mídia inspeciona o documento principal. Na seção Diagnóstico avançado de frames e rede, Inventariar frames solicita a permissão opcional webNavigation para enumerar os frames da aba atual. O navegador pode pedir acesso a informações de navegação; a extensão usa a API sob demanda, apenas para a aba selecionada. Se a permissão não for concedida, o relatório permanece limitado ao documento principal. Nenhuma permissão de origem é concedida por esse botão. O inventário exibe origem, frameId, pai, estado e contagens de referências dos documentos acessíveis. A inspeção de conteúdo exige origem selecionada e permissão de host (ou activeTab para o documento principal); erros de um frame não interrompem os demais.
O botão Atualizar rede exibe contagens dos eventos M3U8 já visíveis ao webRequest na sessão atual, origem iniciadora, destino, frameId, status/duplicidade e sinal de cache quando disponível. Os dados de diagnóstico são resumidos a até 40 linhas e não incluem caminhos, queries, cabeçalhos ou URLs completas. As requisições de outras abas e sem vínculo com uma aba (tabId -1) são ignoradas, pois não é possível atribuí-las com segurança. Web Workers não são inspecionados. Se não houver eventos visíveis, o painel não distingue ausência de tráfego de falta de permissão ou eventos não expostos pelo navegador. Não existe mecanismo de contorno de controles de acesso. Testes automatizados usam APIs simuladas e domínios fictícios; a validação real no Edge com mídia própria/autorizada permanece pendente.
