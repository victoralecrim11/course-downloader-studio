# Linux — prévia Avalonia

A migração mantém a aplicação WPF e seu pipeline Windows intactos. O novo projeto usa .NET 10 e Avalonia 11.3.12, reaproveitando CourseDownloader.Core sem copiar a lógica de downloads ou FFmpeg.

## Estado da migração

| Recurso | Prévia Linux |
| --- | --- |
| Importação TXT, CSV, JSON e texto | Implementado |
| Seleção de pasta e edição de metadados por aula | Implementado |
| Biblioteca MP4, downloads simultâneos, progresso e cancelamento | Implementado |
| Compilação por módulo/curso e temas claro/escuro | Implementado |
| Extensão | Exportação e importação manual TXT/JSON |
| Native Messaging seguro, histórico protegido, OAuth YouTube e paridade WPF | Pendente |
| AppImage, pacote Arch, DEB, RPM, Flatpak | Pendente |

A prévia não salva URLs/tokens em histórico, não altera MP4 locais ao editar metadados e não inclui upload YouTube. Não é substituta da edição Windows. Avalonia 11 utiliza X11; no KDE Wayland, precisa de XWayland. Não foi validada em hardware CachyOS.

## CachyOS / Arch Linux x86_64

1. Instale o FFmpeg pelos repositórios da distribuição: `sudo pacman -S --needed ffmpeg`. Se usa KDE Wayland, confirme que XWayland está disponível.
2. Obtenha o motor N_m3u8DL-RE para Linux x64 na [página oficial de releases](https://github.com/nilaoda/N_m3u8DL-RE/releases), conferindo a procedência. Extraia o binário e permita a execução (`chmod +x N_m3u8DL-RE`). O programa não instala motores automaticamente. Informe seu caminho absoluto nas configurações ou use um diretório confiável já presente em PATH.
3. Em uma execução bem-sucedida do [workflow Linux](https://github.com/victoralecrim11/course-downloader-studio/actions/workflows/course-studio-linux.yml), baixe o artefato CourseDownloaderStudio-linux-x64-preview. Extraia o ZIP do GitHub para obter o tar.gz. Se ainda não houver execução verde, o pacote não está validado.

```bash
tar -xzf CourseDownloaderStudio-linux-x64-preview.tar.gz
cd CourseDownloaderStudio-linux-x64-preview
./CourseDownloaderStudio.Avalonia
```

O pacote é self-contained para o runtime .NET, mas depende das bibliotecas gráficas e de sistema da distribuição. Os motores externos não são redistribuídos. Mantenha os arquivos do pacote juntos. Para instalar a atualização, extraia em uma pasta nova, feche a versão antiga e substitua a pasta anterior, sem apagar vídeos ou configurações pessoais.

## Desenvolvimento

Na branch feature/linux-avalonia, com SDK .NET 10 instalado:

```bash
dotnet build src/CourseDownloader.Avalonia -c Release
dotnet run --project src/CourseDownloader.Avalonia -c Release --no-build
COURSE_STUDIO_TEST_FFMPEG="$(command -v ffmpeg)" dotnet run --project tests/CourseDownloader.SmokeTests -c Release
bash scripts/publish-linux.sh
```

Para teste de abertura com servidor X virtual: `VERIFY_LINUX_UI=1 bash scripts/publish-linux.sh` (requer xvfb-run e xauth). O CI testa o núcleo e MP4 sintéticos com FFmpeg, além de abrir a janela e validar importação/progresso/tema. Não faz downloads reais nem usa contas Google.

## Próximas etapas

- Portar edição em lote, renomeação, pausa individual e histórico.
- Extrair serviços OAuth e persistência do WPF e usar Secret Service/KWallet no Linux, sem fallback de tokens em texto puro.
- Migrar host Native Messaging com manifestos locais por navegador e armazenamento protegido.
- Testar KDE/XWayland em CachyOS e empacotar AppImage e pacote Arch após validação e revisão de licenças.

Use apenas vídeos autorizados. A autorização para baixar não implica autorização para publicar. Nenhuma proteção ou política da máquina deve ser contornada.
