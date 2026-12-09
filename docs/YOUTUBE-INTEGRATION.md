# YouTube Studio — integração inicial

Use apenas vídeos próprios ou com licença/autorização de publicação no YouTube, inclusive em modo privado. A autorização de assistir/baixar um curso não implica direito de publicar.

1. Crie um projeto em https://console.cloud.google.com/ e habilite YouTube Data API v3.
2. Configure a tela de consentimento OAuth e usuários de teste conforme as exigências do Google. Crie um client OAuth do tipo Aplicativo para computador e baixe o JSON. Não coloque credenciais no Git.
3. Abra a aba YouTube Studio, clique Conectar Google e selecione esse JSON. Autorize no navegador. A aplicação usa Google.Apis.YouTube.v3 com PKCE, escopo youtube.force-ssl e armazenamento de tokens somente em memória. Confira o canal mostrado.
4. Carregue MP4 da biblioteca ou selecione arquivos manualmente. Revise título, módulo, visibilidade (privado por padrão), público infantil e opção de playlist. Em modo playlist existente informe o ID de uma playlist do canal conectado.
5. Confirme os direitos e o diálogo de envio. Os vídeos são enviados sequencialmente com progresso pelo SDK oficial. Playlists novas são criadas por curso ou módulo quando selecionado, e itens são adicionados na ordem de envio. A configuração de ordenação do YouTube pode afetar a exibição.
6. Confira os IDs e estados no YouTube Studio. Se uma operação falhar ou for cancelada, verifique o canal antes de repetir; uma resposta perdida pode significar que o upload foi aceito.

## Limitações desta versão
Sem credenciais reais, o login e upload remoto não foram testados. Não há retomada após reiniciar o aplicativo, histórico persistente de uploads, reconciliação automática de playlists nem consulta de processamento final; os IDs de vídeos enviados são lembrados apenas na sessão. O SDK usa upload retomável durante a operação, mas cancelar não garante reversão no servidor. A cota e as políticas do Google e do canal continuam aplicáveis. Desconectar encerra a sessão local, mas não revoga automaticamente a concessão Google.
Referências: https://developers.google.com/youtube/data/reference/rest/v3/videos/insert
https://developers.google.com/youtube/data/guides/using_resumable_upload_protocol
https://developers.google.com/identity/protocols/oauth2/native-app


## Acompanhamento de uploads e diagnóstico
A grade permanece habilitada e somente leitura enquanto uma operação estiver em andamento, preservando as cores. Cada vídeo tem percentual de transferência, velocidade média e estimativa de tempo restante quando houver dados. A barra geral representa a média dos percentuais dos itens selecionados, não a proporção ponderada por bytes.
Recebido significa que o servidor retornou um ID; Processado significa que a consulta videos.list confirmou processamento bem-sucedido. Atualizar situação no YouTube consulta os IDs conhecidos da sessão, sem enviar vídeos. Os contadores separam recebidos, processados, processamento pendente, falhas/rejeições, estados não confirmados, cancelados e itens aguardando, com aviso de playlists pendentes. A contagem total de recebidos inclui os IDs posteriormente rejeitados.
Erros conhecidos de arquivo/metadados individuais não impedem as demais aulas elegíveis. Limites de conta/API, falhas de playlist e respostas ambíguas interrompem a fila para evitar duplicidade; os itens restantes ficam aguardando. Erros da API são apresentados por código e descrição; um envio não confirmado não é repetido automaticamente. O histórico ainda é apenas de sessão: confira o canal antes de reenviar após reiniciar o aplicativo.
Vídeos acima de 15 minutos exigem habilitação de recursos do canal. Use Verificar canal para acessar a verificação oficial. Após habilitar, confira os vídeos rejeitados no YouTube Studio; não há remoção ou reenvio automático. Limites diários do canal são distintos das cotas do projeto Google Cloud.
Referências: https://support.google.com/youtube/answer/71673
https://developers.google.com/youtube/data/reference/rest/v3/errors
https://developers.google.com/youtube/data/guides/implementation/videos
