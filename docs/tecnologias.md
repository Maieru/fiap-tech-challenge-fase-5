# FIAP X — Tecnologias propostas

Para a [Fase 5](Enunciado/Proposta%20do%20Tech%20Challenge%20Fase%205.md), a recomendação é usar **PostgreSQL** para os dados relacionais, **Apache Kafka** para a comunicação assíncrona, **ASP.NET Core** para as APIs e **Azure** para a infraestrutura em nuvem. O processamento fica em um **.NET Worker Service** que executa o FFmpeg.

Essa combinação permite consultar o histórico enquanto os vídeos são processados e aumentar o número de processadores sem replicar as APIs na mesma proporção. A [separação dos microsserviços](separacao-dos-microsservicos.md) detalha os contratos e as responsabilidades. Este documento explica as escolhas técnicas e propõe como executar o sistema localmente e no Azure.

## Tecnologias por componente

| Componente | Tecnologia proposta | Papel no FIAP X |
| --- | --- | --- |
| Auth Service | C#, ASP.NET Core Web API e Identity | Cadastrar usuários, verificar credenciais e emitir tokens de acesso JWT. |
| Video Service | C#, ASP.NET Core Web API e EF Core | Receber vídeos, manter o histórico, autorizar downloads e coordenar notificações. |
| Video Processor | C#, .NET Worker Service, FFmpeg e `System.IO.Compression` | Consumir pedidos, extrair imagens, criar o ZIP e publicar o resultado. |
| Persistência | PostgreSQL com Npgsql | Armazenar contas, metadados, estados e registros de mensageria. |
| Mensageria | Apache Kafka ou Azure Event Hubs com `Confluent.Kafka` | Distribuir pedidos entre processadores e comunicar mudanças de estado. |
| Arquivos | Azurite localmente e Blob Storage no Azure | Guardar vídeos originais e ZIPs em armazenamento de objetos. |
| E-mail | Mailpit localmente e Azure Communication Services Email no Azure | Avisar o proprietário quando o processamento falha. |
| Frontend | React e TypeScript | Oferecer login, envio, acompanhamento e download. |

## Por que essas tecnologias?

### ASP.NET Core e .NET para o backend

A proposta usa **.NET 10 LTS** como base dos três serviços. A [política de suporte da Microsoft](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) prevê manutenção dessa versão até novembro de 2028. A equipe pode compartilhar ferramentas de compilação, testes e diagnóstico, mantendo cada serviço em uma imagem Docker independente.

O Auth Service usa o ASP.NET Core Identity para gerenciar contas e validar credenciais. Como os [tokens padrão da API do Identity](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-api-authorization?view=aspnetcore-10.0) têm formato próprio, o serviço precisa configurar um emissor de JWT para cumprir o contrato entre as APIs. O Video Service valida o token e usa o identificador do usuário para restringir consultas e downloads.

O [Worker Service](https://learn.microsoft.com/en-us/dotnet/core/extensions/workers) executa o consumidor Kafka em segundo plano. Só a imagem do Video Processor precisa incluir o FFmpeg. Para preservar o comportamento do [protótipo](codigo-original.md), o processador extrai uma imagem PNG por segundo com `fps=1` e reúne as imagens em um ZIP.

### PostgreSQL para contas e histórico

Na primeira versão, uma instância PostgreSQL pode hospedar dois bancos, cada um com credenciais e migrações próprias. As APIs usam Entity Framework Core com o [provedor Npgsql](https://www.npgsql.org/efcore/).

| Banco proposto | Serviço responsável | Dados |
| --- | --- | --- |
| `auth_db` | Auth Service | Contas, e-mails, hashes de senha e demais dados de identidade. |
| `fiap_videos` | Video Service | Proprietário, chaves dos arquivos, estado, datas, mensagens pendentes e eventos já consumidos. |

O Video Service consegue gravar o vídeo como `Pending` e o pedido de processamento na mesma transação do PostgreSQL. Essa técnica, chamada *Transactional Outbox*, permite retomar a publicação após uma indisponibilidade do Kafka. O Video Processor recebe pelo comando os dados de que precisa e dispensa acesso aos dois bancos.

Para a consulta mais frequente da tela de histórico, a proposta inicial é um índice por usuário e data de envio. A equipe pode avaliar a necessidade de Redis depois de medir a latência dessa consulta.

### Apache Kafka para pedidos e eventos

O Video Service publica `ProcessVideo` em `video.commands`. Os processadores do grupo `video-processor` dividem as partições desse tópico e publicam os eventos de início, conclusão e falha em `video.events`. O grupo `video-service` consome esses eventos e atualiza o histórico. O [cliente Confluent.Kafka para .NET](https://docs.confluent.io/kafka-clients/dotnet/current/overview.html) atende aos dois serviços.

O Kafka mantém os registros durante o período de retenção e permite retomar o consumo a partir de uma posição salva. A equipe precisa dimensionar a retenção, acompanhar o atraso dos consumidores e tratar mensagens repetidas. A chave `videoId` relaciona as mensagens ao vídeo. Vídeos e ZIPs permanecem no armazenamento de objetos.

Para a demonstração, a proposta é começar com duas partições em `video.commands` e dois processadores. Dois vídeos atribuídos a partições diferentes podem ser processados em paralelo. Com esse desenho, uma terceira instância só receberá trabalho se houver mais partições disponíveis.

## Do ambiente local ao Azure

O [plano para o Azure](azure.md) separa as integrações implementadas da infraestrutura prevista para a demonstração.

| Função | Desenvolvimento local | Destino proposto no Azure |
| --- | --- | --- |
| APIs e processador | Contêineres Docker | Container Apps, com escala por serviço |
| Imagens | Build local | Container Registry |
| Banco relacional | PostgreSQL em contêineres | PostgreSQL Flexible Server com bancos separados |
| Mensageria | Apache Kafka | Event Hubs Standard com protocolo Kafka |
| Vídeos e ZIPs | Azurite | Contêiner privado no Blob Storage |
| Frontend | React e proxy do Vite | Container Apps com Caddy e Azure API Management |
| E-mail de falha | Mailpit | Azure Communication Services Email |
| Observabilidade | OpenTelemetry, Grafana, Prometheus, Loki e Tempo | Mesma stack em Container Apps e diagnósticos do Event Hubs no Azure Monitor |

### Cuidados na implantação

- Medir CPU, memória e disco temporário por vídeo. O original, os PNGs e o ZIP podem ocupar espaço simultaneamente.
- Preservar o acesso autenticado aos downloads pela API. Apenas os dois serviços de vídeo precisam acessar o contêiner de blobs.
- Planejar o consumo de créditos por hora do Event Hubs, o tempo ativo dos workers, o armazenamento e a saída de dados. Verificar os benefícios disponíveis na assinatura antes da demonstração.

## Qualidade e entrega

- **Testes.** Usar xUnit para validar as transições de estado e a autorização por proprietário. Nos testes de integração, usar Testcontainers para iniciar PostgreSQL e Kafka e verificar a publicação de pedidos pendentes e o consumo de eventos duplicados.
- **CI/CD.** Usar GitHub Actions para compilar, executar testes e gerar as imagens Docker. Na etapa de entrega para o Azure, publicar as imagens no Container Registry e atualizar o Container Apps.
- **Infraestrutura.** Manter o Docker Compose local. No Azure, o [bootstrap](../infra/bootstrap/README.md) prepara o backend e a autenticação do GitHub Actions. O [shared](../infra/shared/README.md) define os recursos comuns aos serviços.
- **Monitoramento.** Acompanhar o tempo entre upload e conclusão, o atraso de cada grupo Kafka, os pedidos pendentes na tabela de saída e a taxa de falhas do FFmpeg. Incluir o `videoId` nos logs dos dois serviços para rastrear um processamento.
