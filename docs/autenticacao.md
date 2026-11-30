# Autenticação e autorização

## Fluxo

A autenticação usa ASP.NET Core Identity, JWT e Refresh Token.

1. Login com e-mail e senha.
2. A API valida o usuário no Identity.
3. É criada uma sessão com identificador próprio (`sid`).
4. A API devolve um JWT de curta duração.
5. O Refresh Token fica em cookie `HttpOnly` e apenas seu hash é armazenado no PostgreSQL.
6. Ao renovar, o refresh token é rotacionado.
7. Logout, inativação do usuário e redefinição de senha revogam sessões.

## Perfis

- `Administrador`: usuários, fontes, coletas, documentos e configurações.
- `Operador`: fontes, coletas e documentos.
- `Consulta`: leitura.
- `AdministradorPlataforma`: gerencia empresas (criar, listar, ativar e desativar). Não pode ser atribuído pela tela de usuários de uma empresa. O administrador inicial (`BootstrapAdmin`) recebe este papel e fica na "Empresa padrão".

## Empresa (multi-tenant)

Todo usuário pertence a uma empresa. O JWT carrega a claim `empresa_id` e a API filtra fontes, coletas, documentos, auditoria, usuários e chaves de API por ela (filtro global do EF Core). Sem empresa no contexto, nada é retornado. Um Administrador cria e lista apenas usuários da própria empresa, e o login de usuário de empresa inativa é recusado. O worker de coleta automática roda em modo sistema, fora desse filtro.

## API Key

A API pública (`/api/v1`) e o servidor MCP (`/mcp`) usam chaves de API, não JWT.

- Formato: `isk_<prefixo>_<segredo>`. O segredo é mostrado uma única vez, na criação.
- Enviada em `X-Api-Key: isk_...` ou `Authorization: Bearer isk_...`.
- Só o prefixo (8 caracteres) e o hash SHA-256 ficam no banco; a comparação usa tempo constante.
- Escopos `leitura` (sempre) e `escrita`, expressos pela claim `scope`; a chave também carrega `empresa_id` e `api_key_id`.
- Recusada se estiver revogada, expirada ou se a empresa estiver inativa.
- Policies `ApiPublicaLeitura` e `ApiPublicaEscrita` (esquema `ApiKey`); o JWT continua sendo o esquema padrão das rotas internas.
- Limite de 120 requisições por minuto por chave (`429` ao exceder).
- Gerenciada por um Administrador em **Configurações > Chaves de API** (`/api/api-keys`) e registrada na auditoria; o responsável pelas ações da chave aparece como `API: <nome da chave>`.

Detalhes de uso em [api-publica.md](api-publica.md).

## Duração

- Access Token: 30 minutos.
- Refresh Token: 7 dias.

## Segurança

- Não existe cadastro público.
- Senhas são tratadas pelo ASP.NET Core Identity; senha em texto puro não é persistida.
- O valor bruto do refresh token não é persistido.
- A chave JWT deve vir de variável de ambiente/user-secrets e ter pelo menos 64 caracteres.
- Cada JWT contém `sid`; a API valida se a sessão continua ativa em `OnTokenValidated`.
