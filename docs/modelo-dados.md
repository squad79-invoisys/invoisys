# Modelo de dados inicial

## Fonte

Representa uma origem monitorada.

Principais campos: nome, URL, tipo, status, periodicidade, criação e auditoria de alteração.

Tipos iniciais: `Rss`, `Atom`, `WebHtml`.

## ExecucaoColeta

Representa uma execução sobre uma Fonte.

- `Manual`: deve ter `SolicitadaPorUsuarioId`.
- `Automatica`: não possui usuário solicitante.
- Estados iniciais: `EmAndamento`, `Concluida`, `Falhou`.

Relação: uma Fonte possui várias execuções.

## Documento

Representa o conteúdo encontrado em uma execução.

São preservados:

- título;
- URL original;
- origem e tipo;
- data de publicação, quando disponível;
- data de coleta;
- conteúdo textual, quando possível;
- metadados em JSON (`jsonb` no PostgreSQL);
- hash para detectar mudanças de conteúdo futuramente.

Relação: uma execução pode gerar vários documentos.

## Empresa

Tabela `empresas`: `Id`, `Nome`, `Documento` (CNPJ, opcional e único), `Ativa` e `CriadoEm`. É a fronteira de isolamento (multi-tenant). A migration `AdicionaEmpresasEApiKeys` cria a "Empresa padrão", que recebe todos os dados existentes.

`EmpresaId` (obrigatório, com FK e índice para `empresas`) existe em `usuarios`, `fontes`, `execucoes_coleta`, `documentos` e `registros_auditoria`. O `ColetaExecutor` propaga o `EmpresaId` da Fonte para a execução e para os documentos.

O índice único de documentos é `(EmpresaId, UrlOriginal, Hash)`: a mesma URL com o mesmo conteúdo pode existir em empresas diferentes, mas não duas vezes na mesma.

## ApiKey

Tabela `api_keys`, uma chave de API por integração de uma empresa.

| Campo | Descrição |
| --- | --- |
| `Id` | Identificador |
| `EmpresaId` | Empresa dona da chave (FK) |
| `Nome` | Nome da integração |
| `Prefixo` | 8 caracteres, único e indexado, usado para localizar a chave |
| `Hash` | SHA-256 em hexadecimal do segredo; o valor bruto nunca é persistido |
| `Escopos` | `text[]` com `leitura` e/ou `escrita` |
| `CriadaEm`, `CriadaPorUsuarioId` | Criação e usuário responsável (FK para `usuarios`) |
| `ExpiraEm`, `RevogadaEm` | Validade opcional e revogação |
| `UltimoUsoEm` | Atualizado no máximo uma vez por minuto |

## Identidade

O ASP.NET Core Identity mantém usuários, roles, claims e dados de autenticação. A tabela de refresh tokens mantém a sessão e a revogação sem armazenar o token bruto.
