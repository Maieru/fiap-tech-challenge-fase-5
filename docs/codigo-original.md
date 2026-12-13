# FIAP X — Como funciona o código original

O protótipo recebe um vídeo pelo navegador, extrai **uma imagem PNG por segundo** e reúne as imagens em um arquivo ZIP para download. Por exemplo, um vídeo de 10 segundos gravado a 30 quadros por segundo gera cerca de 10 imagens, embora contenha 300 quadros.

A aplicação usa Go 1.21, Gin para atender às requisições HTTP e FFmpeg para extrair as imagens. O [main.go](Enunciado/C%C3%B3digo%20Original/main.go) concentra o servidor, o processamento e a página HTML com CSS e JavaScript. O [Dockerfile](Enunciado/C%C3%B3digo%20Original/Dockerfile) instala o FFmpeg e inicia a aplicação com `go run main.go`.

## Do envio ao download

1. **Seleção do vídeo.** Ao abrir [http://localhost:8080](http://localhost:8080), o usuário vê o formulário e a lista de arquivos já processados. Ao clicar em **Processar Vídeo**, o navegador envia um arquivo no campo `video` de uma requisição `multipart/form-data` para `POST /upload`.
2. **Validação e gravação.** A função `handleVideoUpload` verifica a extensão do nome, sem diferenciar maiúsculas de minúsculas. Aceita `.mp4`, `.avi`, `.mov`, `.mkv`, `.wmv`, `.flv` e `.webm`. O servidor salva o arquivo em `uploads/` com a data e a hora do envio como prefixo. A extensão, por si só, não garante que o FFmpeg consiga ler o conteúdo.
3. **Extração das imagens.** A função `processVideo` executa o FFmpeg com o filtro `fps=1`. As imagens recebem nomes sequenciais, como `frame_0001.png` e `frame_0002.png`, em uma pasta temporária.
4. **Compactação.** A função `createZipFile` percorre os PNGs encontrados. Para cada imagem, `addFileToZip` adiciona o arquivo à raiz do ZIP usando a compressão Deflate. O servidor grava o ZIP em `outputs/`.
5. **Resposta e download.** O navegador exibe uma mensagem de espera enquanto o servidor trabalha. Em caso de sucesso, recebe um JSON com a contagem de imagens, os nomes dos PNGs e o nome do ZIP. A página mostra o link **Download ZIP** e atualiza a lista de arquivos.

O processamento é **síncrono**. A requisição de envio fica aberta até o servidor concluir o trabalho ou encontrar um erro. O download acontece em uma segunda requisição, quando o usuário clica no link.

## Exemplo de processamento

Considere o envio de `aula.mp4` em 15/08/2025 às 14h30min05s, com duas imagens extraídas. O servidor usa a marca de tempo `20250815_143005` para nomear os arquivos e a pasta de trabalho.

| Caminho no servidor | O que acontece após o processamento |
| --- | --- |
| `uploads/20250815_143005_aula.mp4` | O servidor tenta apagar o vídeo somente em caso de sucesso. Em caso de falha, o arquivo pode permanecer no disco. |
| `temp/20250815_143005/` | Contém os PNGs durante a extração. Ao sair de `processVideo`, o servidor tenta remover a pasta mesmo em caso de erro. |
| `outputs/frames_20250815_143005.zip` | Fica disponível para download. O código não define um prazo de exclusão. |

Nesse exemplo, a resposta de `POST /upload` tem código HTTP 200 e traz os dados do ZIP em JSON.

```json
{
  "success": true,
  "message": "Processamento concluído! 2 frames extraídos.",
  "zip_path": "frames_20250815_143005.zip",
  "frame_count": 2,
  "images": ["frame_0001.png", "frame_0002.png"]
}
```

O campo `zip_path` contém apenas o nome do arquivo. A página monta o endereço de download acrescentando esse nome a `/download/`, o que resulta em `/download/frames_20250815_143005.zip`.

## Rotas HTTP

| Método e rota | Comportamento |
| --- | --- |
| `GET /` | Entrega a página de envio e listagem de arquivos. |
| `POST /upload` | Recebe e processa um vídeo. Retorna o resultado em JSON. |
| `GET /api/status` | Procura arquivos `*.zip` em `outputs/` e retorna a lista em `files` e a quantidade em `total`. |
| `GET /download/:filename` | Envia o arquivo de `outputs/` como anexo do tipo `application/zip`. |
| `GET /uploads/...` e `GET /outputs/...` | Permitem acesso direto aos arquivos presentes nessas pastas. |

A página consulta `/api/status` ao abrir e após cada envio bem-sucedido. Cada item contém o nome (`filename`), o tamanho em bytes (`size`), a data da última modificação (`created_at`) e o endereço de download (`download_url`). Sem arquivos, a resposta é `{"files":null,"total":0}`.

Apesar do nome, **`/api/status` lista os ZIPs encontrados em disco**. A aplicação não registra o progresso de cada vídeo. Como o ZIP é criado diretamente em `outputs/`, a listagem pode incluir um arquivo que ainda está sendo gravado.

## Como a aplicação comunica falhas

| Situação | Resposta do servidor |
| --- | --- |
| Campo `video` ausente, falha ao receber o arquivo ou extensão recusada | HTTP 400 com `success: false` e uma mensagem. |
| Falha ao criar ou gravar o vídeo em `uploads/` | HTTP 500 com `success: false` e uma mensagem. |
| Erro do FFmpeg, ausência de PNGs ou falha detectada ao criar o ZIP | **HTTP 200 com `success: false`** e uma mensagem. |
| Arquivo solicitado para download inexistente | HTTP 404 com `{"error":"Arquivo não encontrado"}`. |

Por isso, quem integra com `POST /upload` precisa verificar o campo `success` antes de oferecer o download. A própria página faz essa verificação e exibe `message` quando o processamento falha.

## Limites do protótipo em relação à Fase 5

A [proposta do Tech Challenge](Enunciado/Proposta%20do%20Tech%20Challenge%20Fase%205.md) pede recursos que o código original ainda não oferece.

- **Envios simultâneos.** O servidor pode atender a requisições concorrentes, mas o nome da pasta temporária e o do ZIP dependem apenas do horário até o segundo. Dois envios no mesmo segundo, mesmo com nomes diferentes, podem misturar ou sobrescrever imagens e disputar o mesmo ZIP.
- **Picos e interrupções.** Cada envio executa o FFmpeg na própria requisição. Não há fila persistente, controle explícito de concorrência ou retomada automática de trabalhos interrompidos.
- **Usuários e histórico.** Não há login nem vínculo entre arquivos e usuários. Todos veem a mesma lista de ZIPs. Os arquivos ficam no disco local e não há banco de dados com o histórico dos envios ou das falhas.
- **Notificações.** O usuário recebe a mensagem de erro na página. Não há envio de aviso por e-mail ou outro canal.
