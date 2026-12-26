# fiap-tech-challenge-fase-5

## Executar localmente

Na raiz do repositório, inicie o ambiente de desenvolvimento com Docker Compose.

```powershell
docker compose -f src/docker-compose.yml up -d --build
```

Abra o [FIAP X](http://127.0.0.1:5173), crie uma conta e envie um vídeo por vez. Em **Histórico**, acompanhe o processamento, baixe o original ou escolha **Baixar ZIP** quando o vídeo estiver concluído.

O [guia do frontend](src/Frontend/README.md) explica como executar o React fora do Docker e testar o fluxo no navegador.

## Documentação

Consulte a [estrutura do projeto](docs/estrutura-do-projeto.md) para localizar as soluções .NET, os microsserviços e os testes.

O [guia do Auth Service](docs/auth-service.md) mostra como criar uma conta, obter um JWT e usá-lo no Video Service pelo Docker Compose.
