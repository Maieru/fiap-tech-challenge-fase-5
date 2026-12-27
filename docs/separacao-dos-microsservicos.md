# FIAP X — Proposta de separação dos microsserviços

A proposta para a [Fase 5](Enunciado/Proposta%20do%20Tech%20Challenge%20Fase%205.md) divide o backend em três microsserviços. O **Auth Service** identifica o usuário, o **Video Service** gerencia os vídeos e o histórico de cada usuário, e o **Video Processor** transforma vídeos em arquivos ZIP. O frontend fica separado e consome as duas APIs HTTP.

No [código original](codigo-original.md), a requisição de upload permanece aberta enquanto o FFmpeg extrai as imagens e o servidor cria o ZIP. Na arquitetura proposta, o usuário recebe um identificador assim que o envio é aceito e pode acompanhar o processamento pelo histórico. O Video Service e o Video Processor trocam comandos e eventos pelo protocolo Kafka, usando **Apache Kafka** no Compose e **Azure Event Hubs** na proposta de nuvem.

## Visão geral

```mermaid
flowchart LR
    UI[Frontend] -->|Cadastro e login| Auth[Auth Service]
    Auth --> Users[(Banco de usuários)]
    UI -->|Envio, histórico e download| Video[Video Service]
    Video --> Videos[(Banco de vídeos)]
    Video -->|Grava o vídeo e lê o ZIP| Storage[(Blob Storage ou Azurite)]
    Video -->|Publica comando| Jobs
    subgraph Kafka["Kafka ou Event Hubs"]
        Jobs["video.commands"]
        Events["video.events"]
    end
    Jobs -->|Consumo de comandos| Worker[Video Processor]
    Worker -->|Lê o vídeo e grava o ZIP| Storage
    Worker -->|Publica eventos| Events
    Events -->|Consumo de eventos| Video
    Video -->|Avisa sobre falha definitiva| Mail[Azure Communication Services ou Mailpit]
```

O tópico `video.commands` recebe pedidos de processamento e o tópico `video.events` registra as mudanças de estado. Os vídeos e ZIPs ficam no armazenamento de objetos. Pelo Kafka circulam apenas identificadores, referências aos arquivos e dados do processamento.

## Responsabilidades e dados de cada serviço

### Auth Service — identidade

Cuida do cadastro, da validação de credenciais e da emissão de tokens JWT. Mantém os dados de conta, incluindo e-mail e hash da senha, em seu próprio banco. O identificador do usuário no token permite que o Video Service associe cada envio ao seu proprietário sem consultar as tabelas de autenticação.

### Video Service — gestão dos vídeos e histórico

É a fonte de informação sobre o estado de cada vídeo. Valida o upload, armazena o original, registra o pedido de processamento e atualiza o histórico conforme recebe os eventos do Video Processor. Também autoriza o download e coordena a notificação de falhas.

Seu banco guarda o identificador do vídeo, o proprietário, o nome original, as referências ao vídeo e ao ZIP, o estado, as datas de envio, início e término, a quantidade de imagens e o motivo de uma eventual falha.

O histórico fica neste serviço porque a listagem e o download dependem dos mesmos dados de propriedade e de processamento. Assim, a tela pode exibir inclusive os vídeos que ainda não têm ZIP ou que terminaram com erro.

### Video Processor — extração e compactação

Cada instância consome comandos de `video.commands`, baixa o vídeo, executa o FFmpeg para extrair **uma imagem PNG por segundo**, compacta as imagens, grava o ZIP e publica o resultado em `video.events`. Os arquivos temporários ficam em uma pasta exclusiva de cada execução e são removidos ao final.

O processador trabalha com identificadores e referências aos arquivos. Dispensa banco próprio, acesso às tabelas dos demais serviços e API pública.

### Frontend — interação com o usuário

O frontend oferece as telas de login, envio e histórico. Usa o Auth Service para autenticar o usuário e o Video Service para todas as operações com vídeos. Enquanto houver trabalhos pendentes ou em andamento, a tela pode consultar periodicamente a API para atualizar os estados.

## Do envio ao download

1. O usuário faz login no Auth Service. O frontend recebe o JWT e o envia nas chamadas ao Video Service.
2. Em `POST /videos`, o Video Service valida o token e o arquivo, gera um `videoId` e salva o original sob uma chave exclusiva. Dois vídeos chamados `aula.mp4` enviados no mesmo segundo recebem chaves diferentes.
3. Na mesma transação do banco, o Video Service registra o vídeo como `Pending` e grava o comando `ProcessVideo` em uma tabela de saída (*Transactional Outbox*). Depois da confirmação da transação, responde `202 Accepted` com o `videoId`.
4. Um publicador do Video Service lê a tabela de saída e publica o comando em `video.commands`. A instância do Video Processor responsável pela partição lê o comando e publica `VideoProcessingStarted` em `video.events`.
5. Após gravar o ZIP, o processador publica `VideoProcessingCompleted`. Se o processamento falhar de forma definitiva, publica `VideoProcessingFailed`. O Video Service consome o evento e atualiza o histórico.
6. O frontend consulta `GET /videos` para listar os envios do usuário ou `GET /videos/{videoId}/details` para acompanhar um deles. Em `GET /videos/{videoId}/download`, o Video Service verifica a propriedade do vídeo e libera o ZIP somente quando o estado é `Completed`.

As rotas são uma proposta de contrato. O Video Service identifica o proprietário pelo token validado em cada requisição e restringe as consultas a esse usuário.

## Mensageria com Apache Kafka

### Tópicos e grupos de consumidores

| Tópico | Produtor | Grupo consumidor | Mensagens |
| --- | --- | --- | --- |
| `video.commands` | Video Service | `video-processor` | `ProcessVideo` |
| `video.events` | Video Processor | `video-service` | Eventos de início, conclusão e falha |

Os produtores usam `videoId` como chave. Com o mesmo particionamento, os eventos de um vídeo vão para a mesma partição de `video.events`, onde o Kafka preserva a ordem de gravação. A ordenação vale dentro de cada [partição do tópico](https://kafka.apache.org/42/getting-started/introduction/).

Todas as instâncias do Video Processor participam do grupo `video-processor`. Cada partição é atribuída a um consumidor do grupo por vez. Com duas partições e dois consumidores, dois vídeos em partições diferentes podem ser processados simultaneamente. Um terceiro consumidor ficaria ocioso até haver mais partições disponíveis.

### Contratos das mensagens

Cada mensagem inclui um `messageId` para identificar entregas repetidas e um `videoId` para relacioná-la ao histórico. O comando solicita uma ação ao processador. Os eventos informam ao Video Service o que ocorreu.

| Mensagem | Quem publica | Dados adicionais | Efeito esperado |
| --- | --- | --- | --- |
| `ProcessVideo` | Video Service | Chave do vídeo original | Uma instância do Video Processor assume o trabalho. |
| `VideoProcessingStarted` | Video Processor | Horário de início | O histórico passa para `Processing`. |
| `VideoProcessingCompleted` | Video Processor | Chave do ZIP, quantidade de imagens e horário de término | O histórico passa para `Completed` e o download é liberado. |
| `VideoProcessingFailed` | Video Processor | Motivo da falha e horário de término | O histórico passa para `Failed` e o Video Service agenda o aviso ao usuário. |

O histórico pode levar alguns instantes para refletir um evento. Um evento de início atrasado deve ser ignorado se o vídeo já estiver em `Completed` ou `Failed`.

## Picos de demanda e recuperação de falhas

Cada grupo registra, por partição, a posição da próxima leitura (*offset*). A proposta usa [confirmação manual de offsets](https://kafka.apache.org/42/javadoc/org/apache/kafka/clients/consumer/KafkaConsumer.html) e processa um registro por vez em cada partição. Uma interrupção pode provocar nova leitura do mesmo registro, por isso os serviços precisam tolerar repetições.

| Situação | Comportamento proposto |
| --- | --- |
| Os pedidos se acumulam | A equipe monitora o atraso dos consumidores (*lag*) e aumenta as instâncias até o limite das partições. A retenção dos tópicos deve cobrir o maior período previsto de indisponibilidade e recuperação, pois registros podem expirar antes da leitura. |
| O Kafka fica indisponível após o upload | O comando permanece na tabela de saída. O publicador tenta novamente e só marca o comando como enviado quando o Kafka confirma a gravação. |
| O FFmpeg demora para concluir | Cada instância conclui um comando antes de ler o próximo. O Worker limita a duração de cada tentativa e dimensiona o [intervalo máximo entre leituras](https://docs.confluent.io/platform/current/clients/librdkafka/html/md_CONFIGURATION.html) para acomodar as tentativas e a publicação dos eventos. |
| Um processador é interrompido | O Video Processor só avança o offset do comando após o Kafka confirmar a publicação do evento final. Se houver nova execução, ela grava o ZIP em uma chave exclusiva para evitar sobrescritas. |
| Um evento chega mais de uma vez | O Video Service registra o `messageId` e atualiza o histórico na mesma transação. Só depois avança o offset. Para cada vídeo, aceita apenas o primeiro resultado final e agenda no máximo um aviso de falha. |
| O processamento falha | O processador repete operações com falhas temporárias até um limite. Se esgotar as tentativas ou identificar um vídeo inválido, publica `VideoProcessingFailed`. |
| Uma mensagem tem formato inválido | O consumidor publica o registro e o motivo do erro em `video.commands.dlq` ou `video.events.dlq`, conforme a origem. Só avança o offset após a confirmação dessa publicação. A equipe monitora esses tópicos para corrigir e reenviar as mensagens. |

A resposta `202 Accepted` indica que o original foi armazenado e o pedido foi registrado de forma durável. Se o banco falhar depois da gravação do arquivo, o serviço deve sinalizar erro no envio e remover o objeto sem registro correspondente.

## Decisões para a primeira versão

- **Persistência.** Auth Service e Video Service podem usar bancos separados na mesma instância PostgreSQL, cada um com suas credenciais e migrações. O Azurite emula o Blob Storage para vídeos e ZIPs em desenvolvimento.
- **Notificações.** O Auth Service inclui o e-mail no JWT. O Video Service guarda o endereço no upload e registra o aviso pendente junto com o estado `Failed`. Um worker envia o aviso pelo [Mailpit local ou pelo Azure Communication Services](video-service.md#avisos-de-falha-por-e-mail). Se o provedor ficar indisponível, o worker repete apenas o envio.
- **Implantação.** O Docker Compose pode iniciar as APIs, o frontend, o Kafka e os demais componentes locais. Para demonstrar o paralelismo, a equipe pode criar `video.commands` com duas partições, iniciar duas instâncias do Video Processor e enviar vídeos cujas chaves sejam distribuídas entre as duas partições.
