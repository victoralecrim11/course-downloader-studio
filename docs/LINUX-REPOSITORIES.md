# Repositórios Linux assinados (x86_64)

O Studio mantém o mesmo aplicativo e identificador de pacote em todos os formatos. Os repositórios abaixo são próprios do projeto, não fazem parte dos repositórios oficiais das distribuições.

| Distribuição | Formato | Instalação após configurar | Atualização |
| --- | --- | --- | --- |
| Arch/CachyOS | pkg.tar.zst | sudo pacman -Syu video-downloader-studio | sudo pacman -Syu |
| Debian 13 / Ubuntu 24.04 | DEB | sudo apt update && sudo apt install video-downloader-studio | sudo apt update && sudo apt upgrade |
| Fedora 44 | RPM | sudo dnf install video-downloader-studio | sudo dnf upgrade |

Kubuntu usa o repositório Ubuntu. Linux Mint e LMDE usam APT; a compatibilidade depende da versão base e das dependências. A validação CI usa contêineres Arch, Debian 13, Ubuntu 24.04 e Fedora 44. Isso não certifica todas as versões, outros derivados, ARM, nem o ambiente gráfico de cada distribuição. Fedora pode exigir uma instalação de FFmpeg com suporte aos codecs desejados para compilação; o RPM depende de /usr/bin/ffmpeg, não força um repositório de codecs de terceiros. N_m3u8DL-RE permanece externo.

## Ativação pelo mantenedor (uma vez)

A publicação só será habilitada após a revisão da nova distribuição e criação de uma chave exclusiva para os repositórios. A workflow `Signed Linux package repositories` valida com uma chave descartável nas PRs; não publica nem usa o segredo de produção nelas.

1. Em Settings > Pages > Build and deployment, escolha GitHub Actions. A URL planejada é https://victoralecrim11.github.io/video-downloader-studio/.
2. Gere uma chave OpenPGP RSA 3072 ou superior dedicada exclusivamente à assinatura dos pacotes (assinatura SHA-256, chave v4 compatível com RPM). Mantenha backup seguro, plano de revogação/rotação e limite o acesso às configurações do repositório. Não use uma chave pessoal. O processo automatizado requer uma chave de assinatura utilizável sem interação; proteja sua cópia privada e jamais a grave no Git.
3. Crie o secret de Actions `STUDIO_PACKAGE_REPO_SIGNING_KEY` com a chave privada ASCII-armored. Crie a variável `STUDIO_PACKAGE_REPO_KEY_FINGERPRINT` com o fingerprint completo (40 caracteres hexadecimais). Não envie a chave privada por chat ou logs.
4. Após revisar e aprovar os formatos e seus avisos de terceiros, crie a variável `STUDIO_PACKAGE_REPOS_ENABLED` com valor `true`. Execute a workflow manualmente na main ou aguarde a conclusão de uma publicação oficial. A configuração das aprovações de licenças de releases continua separada; somente releases estáveis já aprovadas são usadas.
5. Divulgue o fingerprint por um canal confiável independente do download da chave e verifique o site publicado. Não habilite os repositórios dos clientes antes de uma publicação com assinatura válida.

A workflow é acionada por workflow_run após a automação de release (eventos de release gerados pelo GITHUB_TOKEN não disparam outras workflows diretamente). Ela baixa os assets oficiais da última release, verifica seus digests SHA-256 pela API, utiliza os pacotes Arch/DEB existentes e recria o RPM a partir do mesmo TAR.GZ aprovado, verificando versão, commit e avisos. Gera o índice Pacman, o InRelease APT, os metadados RPM e assinaturas dos pacotes Arch/RPM. Os quatro clientes em contêineres instalam o pacote pelos respectivos repositórios sem desabilitar verificação de assinatura. Somente após os testes o site é enviado ao GitHub Pages. A publicação não substitui releases anteriores, mas o índice dos repositórios contém somente a versão estável atual.

## Instalação pelo usuário (após ativação)

Obtenha o script `scripts/configure-linux-repository.sh` do repositório confiável, revise-o, obtenha o fingerprint completo divulgado independentemente pelo mantenedor e execute como usuário normal:

```bash
bash scripts/configure-linux-repository.sh FINGERPRINT_VERIFICADO
```

Substitua FINGERPRINT_VERIFICADO pelo valor real. O script recusa chave diferente, instala apenas a chave pública e configura o gerenciador detectado, usando sudo normal. Depois feche o Studio e execute o comando de instalação da tabela. Em Arch, não execute pacman -Sy isoladamente (evita atualização parcial). Após a instalação inicial, as atualizações chegam pelos comandos habituais. Em Fedora, use DNF para atualizar a edição RPM; o atualizador interno continua atendendo os formatos originais, não instala RPM sem assinatura.

Para atualizar uma instalação nativa já existente, não é necessário desinstalá-la: o gerenciador migra o pacote antigo para video-downloader-studio. Em Arch/CachyOS, aceite a substituição em pacman -Syu. Em APT, sudo apt full-upgrade instala o novo pacote via pacote transitório; em Fedora, sudo dnf upgrade usa Obsoletes. O caminho /opt/course-downloader-studio, os dados e o comando antigo continuam compatíveis. O novo comando é video-downloader-studio. Os assets novos usam video-downloader-studio-*; o coletor aceita releases antigas com nomes históricos, verificando o SHA-256 antes de normalizar o nome. Não apague a pasta de dados do usuário. O Studio deve estar fechado durante a atualização pelo terminal. Em caso de metadados desatualizados após nova publicação, atualize os índices e tente novamente. A chave não é importada automaticamente sem verificação do fingerprint.

## Remoção

Desinstale com sudo pacman -R video-downloader-studio, sudo apt remove video-downloader-studio course-downloader-studio ou sudo dnf remove video-downloader-studio. Para desativar o repositório, remova somente a seção [video-downloader-studio] de /etc/pacman.conf, ou o arquivo /etc/apt/sources.list.d/video-downloader-studio.sources, ou /etc/yum.repos.d/video-downloader-studio.repo. Remova a chave específica se não for mais usada. Os vídeos, o OAuth e as preferências permanecem separados. Nunca desabilite a verificação de assinatura para resolver problemas de configuração.

### Validação das dependências DEB

O pacote declara as bibliotecas nativas do .NET, inclusive ICU (76/74/72), OpenSSL, Kerberos e zlib. A validação sem publicação recompõe Arch e DEB usando o empacotador candidato e o TAR.GZ oficial verificado; não altera releases publicadas. A publicação usa exclusivamente o DEB da release oficial e recusa metadados sem a dependência ICU. Mudanças na política de empacotamento exigem nova revisão do fingerprint de licenças.

A publicação de produção só ocorre quando o commit da última release oficial corresponde ao checkout utilizado para construir os repositórios. Enquanto a revisão de uma versão nova estiver pendente, a execução apenas valida os pacotes candidatos com uma chave descartável e preserva o site já publicado.
