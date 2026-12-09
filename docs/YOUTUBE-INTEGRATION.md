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
