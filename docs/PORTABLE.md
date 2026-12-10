# Course Downloader Studio - Windows x64 portátil

## Versão em um único EXE (recomendada)
1. Abra https://github.com/victoralecrim11/course-downloader-studio/actions/workflows/course-studio-ci.yml
2. Selecione uma execução bem-sucedida da branch main.
3. Em Artifacts, baixe CourseDownloaderStudio-single-file-win-x64. O GitHub Actions entrega um ZIP contendo apenas CourseDownloaderStudio.exe (login pode ser necessário).
4. Extraia o EXE e execute. Não há DLLs ou motores separados para copiar.
5. Use apenas em dispositivos autorizados e para conteúdos cujo download seja permitido.

A publicação self-contained e single-file inclui o runtime .NET 10 para Windows x64, o N_m3u8DL-RE e o FFmpeg. O .NET extrai bibliotecas nativas durante a execução. Ao iniciar um download, o aplicativo extrai e verifica os motores em %LOCALAPPDATA%/CourseDownloaderStudio/tools/<hash>/, reutilizando arquivos íntegros. A preferência de tema permanece em %LOCALAPPDATA%/CourseDownloaderStudio/theme.txt. Não exige SDK, Python ou instalação separada do runtime. O arquivo não altera permissões do Windows; a extração e a execução dos motores dependem das políticas do dispositivo. O espaço em disco usado após executar será maior que o tamanho do EXE.

## Atualizações e validação
Cada push na main gera um novo artefato depois dos testes. A pipeline exige exatamente um arquivo de saída e executa o bundle em modo --verify-package, verificando os hashes dos motores incorporados e executando apenas seus comandos de versão, sem baixar vídeos. O SHA-256 do EXE fica no log da publicação. Os artefatos têm retenção de 30 dias.
O atualizador interno consulta somente releases oficiais publicadas; veja [UPDATES.md](UPDATES.md). Não há publicação automática em Releases enquanto a conformidade de redistribuição dos motores herdados não estiver integralmente auditada. Consulte THIRD-PARTY.md.

## Compilar localmente (somente se autorizado e com SDK disponível)
Na raiz:
```powershell
./scripts/publish-single-file.ps1
```
A saída padrão é artifacts/CourseDownloaderStudio-single-file. Use um diretório vazio ou informe -OutputDirectory. O comando --verify-package é destinado à validação do pacote.
A versão anterior em pasta continua disponível pelo script ./scripts/publish-portable.ps1. Mantenha seus arquivos auxiliares juntos. Não altere restrições de segurança do dispositivo para executar a aplicação.

## Formatos alternativos
O workflow também disponibiliza CourseDownloaderStudio-multi-file-win-x64 como alternativa ao EXE único, com o mesmo código e funcionalidades. Os dois scripts de publicação executam o teste de regressão de importação TXT e atualização da barra de progresso WPF antes de aprovar o pacote. O problema de fechamento durante a importação era uma associação TwoWay a uma propriedade somente leitura, não o empacotamento.


## Publicação local e limpeza de versões antigas
Para atualizar ambas as versões locais, feche o aplicativo e execute, na raiz:
    .\scripts\publish-current.ps1
O script compila e valida os dois pacotes em uma pasta temporária antes de substituir as versões atuais em artifacts/CourseDownloaderStudio-single-file e artifacts/CourseDownloaderStudio-multi-file. Remove somente as pastas de publicação antigas conhecidas; não apaga o código-fonte, as pastas de download ou diretórios desconhecidos. Se detectar mídia, links de sistema de arquivos ou um executável em uso, interrompe a substituição para revisão. Se a nova compilação falhar, mantém os pacotes atuais. Não criar novas pastas permanentes com sufixos de correção a cada atualização.
