# API pública e servidor MCP

O InvoiSys expõe seus dados para outros sistemas por uma **API REST pública** (`/api/v1`) e por um **servidor MCP** (`/mcp`), ambos autenticados por **API Key**. Em produção:

- API: `https://apiinvoisys.rg3code.tech/api/v1`
- Documentação interativa (Swagger): `https://apiinvoisys.rg3code.tech/swagger`
- MCP: `https://apiinvoisys.rg3code.tech/mcp`

## Visão geral

- Autenticação por chave (`isk_...`), sem login de usuário.
- Cada chave pertence a **uma empresa** e só enxerga os dados dela.
- Escopos: `leitura` (sempre) e `escrita` (opcional).
- Limite de **120 requisições por minuto por chave**.
- Respostas no envelope `ApiResponse<T>`.

## Gerar uma chave

1. Entre no InvoiSys como **Administrador** da empresa.
2. Abra **Configurações > Chaves de API**.
3. Clique em criar, informe um nome (ex.: "ERP Financeiro"), os escopos e, se quiser, a validade.
4. Copie a chave exibida. **Ela aparece uma única vez**: o servidor guarda apenas o hash.

Para revogar, use o botão de revogar na mesma tela. A chave deixa de funcionar imediatamente.

Via API interna (JWT de Administrador): `GET/POST /api/api-keys` e `DELETE /api/api-keys/{id}`.

## Autenticação

Envie a chave em um dos formatos:

```http
X-Api-Key: isk_...
```

```http
Authorization: Bearer isk_...
```

O formato `Bearer` existe para clientes MCP e ferramentas que só sabem enviar esse cabeçalho.

## Escopos

| Escopo | Permite |
| --- | --- |
| `leitura` | Todos os endpoints `GET` e as ferramentas MCP de consulta. Sempre incluído. |
| `escrita` | Criar e alterar fontes e disparar coletas. Inclui a leitura. |

Sem o escopo necessário a API responde `403`.

## Limite de requisições

120 requisições por minuto, contadas **por chave**. Ao exceder, a resposta é `429 Too Many Requests`. Espere um pouco antes de tentar de novo.

Além do limite por chave, há um limite **por IP** de 300 requisições por minuto em `/api/v1` e `/mcp`, aplicado antes da autenticação (configurável em `ApiPublica:RateLimitPorIp`). Ele também conta requisições com chave inválida. Ao exceder, a resposta é `429` com `Retry-After`.

## Isolamento por empresa

Todas as consultas são filtradas pela empresa da chave. Um identificador de outra empresa responde `404`, exatamente como um identificador que não existe. Documentos, fontes e coletas de uma empresa nunca aparecem para outra.

## Endpoints

Leitura (escopo `leitura`):

| Método | Rota | Descrição |
| --- | --- | --- |
| GET | `/api/v1/documentos` | Lista documentos (`pagina`, `tamanhoPagina`, `busca`, `tipo`, `contexto`, `dataInicio`, `dataFim`) |
| GET | `/api/v1/documentos/{id}` | Detalhe do documento |
| GET | `/api/v1/documentos/{id}/anexos` | Anexos do documento |
| GET | `/api/v1/documentos/{id}/anexos/{anexoId}/arquivo` | Baixa o arquivo do anexo |
| GET | `/api/v1/fontes` | Lista fontes (`pagina`, `tamanhoPagina`, `tipo`, `status`, `contexto`, `busca`) |
| GET | `/api/v1/fontes/{id}` | Detalhe da fonte |
| GET | `/api/v1/coletas` | Lista coletas (`pagina`, `tamanhoPagina`, `fonteId`, `status`) |
| GET | `/api/v1/coletas/{id}` | Detalhe da coleta |
| GET | `/api/v1/resumo` | Resumo da plataforma |

Escrita (escopo `escrita`):

| Método | Rota | Descrição |
| --- | --- | --- |
| POST | `/api/v1/fontes` | Cadastra uma fonte |
| PUT | `/api/v1/fontes/{id}` | Altera uma fonte |
| PATCH | `/api/v1/fontes/{id}/status` | Ativa ou desativa uma fonte |
| POST | `/api/v1/coletas/fontes/{fonteId}/executar` | Dispara uma coleta manual da fonte |

O Swagger em `/swagger` é a referência completa de parâmetros e corpos.

## Exemplos

Listar os documentos mais recentes:

```bash
curl -H "X-Api-Key: isk_..." \
  "https://apiinvoisys.rg3code.tech/api/v1/documentos?pagina=1&tamanhoPagina=10"
```

Buscar por texto:

```bash
curl -H "Authorization: Bearer isk_..." \
  "https://apiinvoisys.rg3code.tech/api/v1/documentos?busca=nota%20fiscal"
```

Baixar um anexo:

```bash
curl -H "X-Api-Key: isk_..." -o anexo.pdf \
  "https://apiinvoisys.rg3code.tech/api/v1/documentos/{id}/anexos/{anexoId}/arquivo"
```

Cadastrar uma fonte (escopo `escrita`):

```bash
curl -X POST -H "X-Api-Key: isk_..." -H "Content-Type: application/json" \
  -d '{"nome":"Portal NF-e","url":"https://exemplo.gov.br/feed.xml","tipo":"Rss","periodicidadeMinutos":60,"contexto":"nfe"}' \
  https://apiinvoisys.rg3code.tech/api/v1/fontes
```

Disparar uma coleta:

```bash
curl -X POST -H "X-Api-Key: isk_..." \
  https://apiinvoisys.rg3code.tech/api/v1/coletas/fontes/{fonteId}/executar
```

## Formato das respostas

```json
{
  "sucesso": true,
  "mensagem": "Documentos listados com sucesso.",
  "dados": { }
}
```

Em erro, `sucesso` é `false`, `dados` é nulo e `mensagem` explica o problema.

## Erros

| Status | Quando |
| --- | --- |
| 400 | Dados inválidos (validação) |
| 401 | Chave ausente, inválida, revogada ou expirada, ou empresa inativa |
| 403 | A chave não tem o escopo necessário (ex.: `escrita`) |
| 404 | Recurso não existe ou pertence a outra empresa |
| 429 | Limite de 120 requisições por minuto excedido |

## Servidor MCP

O InvoiSys também é um servidor [MCP](https://modelcontextprotocol.io) para assistentes de IA.

- URL: `https://apiinvoisys.rg3code.tech/mcp`
- Transporte: Streamable HTTP
- Autenticação: `Authorization: Bearer isk_...` (também aceita `X-Api-Key`)
- A mesma chave, escopos, isolamento por empresa e limite de requisições da API REST.

### Claude Code

```bash
claude mcp add --transport http invoisys https://apiinvoisys.rg3code.tech/mcp --header "Authorization: Bearer isk_..."
```

Depois peça, por exemplo: "liste os documentos mais recentes do InvoiSys".

### Outros clientes

Clientes que leem um JSON de configuração (a chave exata do arquivo varia por cliente):

```json
{
  "mcpServers": {
    "invoisys": {
      "type": "http",
      "url": "https://apiinvoisys.rg3code.tech/mcp",
      "headers": {
        "Authorization": "Bearer isk_..."
      }
    }
  }
}
```

Para testar: `npx @modelcontextprotocol/inspector`, transporte Streamable HTTP, com o mesmo URL e cabeçalho.

### Ferramentas

Leitura:

| Ferramenta | O que faz |
| --- | --- |
| `listar_documentos` | Busca documentos por texto, tipo, contexto e período, com paginação |
| `consultar_documento` | Detalhe de um documento, com o conteúdo textual (truncado se for longo) |
| `listar_anexos_documento` | Anexos de um documento |
| `baixar_anexo` | Devolve o arquivo (até 5 MB); acima disso, devolve a URL da API pública |
| `listar_fontes` | Lista as fontes |
| `consultar_fonte` | Detalhe de uma fonte |
| `listar_coletas` | Lista as coletas |
| `consultar_coleta` | Detalhe de uma coleta |
| `resumo_plataforma` | Totais da plataforma |

Escrita (exigem o escopo `escrita`; sem ele a ferramenta devolve um erro claro):

| Ferramenta | O que faz |
| --- | --- |
| `criar_fonte` | Cadastra uma fonte |
| `alterar_status_fonte` | Ativa ou desativa uma fonte |
| `executar_coleta` | Dispara uma coleta manual de uma fonte |

## Segurança

- Chaves de usuários desativados ou de empresas desativadas deixam de autenticar imediatamente.
- O Swagger da API interna só existe em desenvolvimento; em produção `/swagger/interna/swagger.json` responde `404`.
- **Anexos arquivados:** o cache dos anexos guardados no armazenamento de objetos é compartilhado por URL entre empresas. Os arquivos são públicos, endereçados pela URL de origem e pelo conteúdo, então duas empresas que coletam a mesma URL reutilizam o mesmo arquivo. Não colete URLs que exijam credenciais ou que devolvam conteúdo diferente por usuário.

## Boas práticas

- Use uma chave por integração, para revogar uma sem afetar as outras.
- Dê `escrita` só a quem precisa.
- Nunca coloque a chave em código-fonte ou em repositório. Se vazar, revogue e gere outra.
- Defina validade para chaves temporárias.
