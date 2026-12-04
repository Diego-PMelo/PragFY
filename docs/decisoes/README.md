# Decisões de arquitetura

Cada arquivo registra uma decisão: o contexto, o que foi decidido e as consequências. Uma decisão nova que substitui outra ganha um arquivo novo, e a antiga é marcada como "Substituída".

| Nº | Decisão | Status |
|---|---|---|
| [0001](0001-monolito-modular-dotnet.md) | Back-end como monolito modular em .NET 10 | Aceita |
| [0002](0002-app-expo.md) | App em React Native com Expo (Android, iOS e web) | Aceita |
| [0003](0003-postgresql.md) | PostgreSQL como banco de dados | Aceita |
| [0004](0004-open-finance-pluggy.md) | Open Finance por um agregador regulado (Pluggy) | Substituída pela 0007 |
| [0005](0005-ia-claude.md) | IA com a Claude API; contas feitas pelo código | Aceita |
| [0006](0006-azure-brasil.md) | Hospedagem no Azure, região Brazil South | Aceita para a Comercial; na Pessoal, substituída pela 0009 |
| [0007](0007-uso-proprio-meu-pluggy.md) | Uso próprio e Open Finance pelo Meu Pluggy (gratuito) | Aceita |
| [0008](0008-duas-edicoes.md) | Duas edições, Pessoal e Comercial, na mesma base de código | Aceita |
| [0009](0009-pessoal-no-pc-com-tailscale.md) | Edição Pessoal no próprio PC, com Docker Compose e Tailscale | Aceita |
| [0010](0010-mes-tipico-por-padroes.md) | Plano pelo mês típico (padrões), com renda extra e o fora do padrão à parte | Aceita |
| [0011](0011-destinos-do-dinheiro.md) | App organizado por destinos do dinheiro (planilha automática) e patrimônio | Aceita |
| [0012](0012-transacoes-pix-ted-e-emprestimo.md) | Transações (PIX e TED) como destino, extrato por categoria e empréstimo como entrada | Aceita |
| [0013](0013-servicos-online.md) | Serviços online como destino próprio; Escolhas vira Outros | Aceita |
| [0014](0014-debito-em-transacoes-e-cartao-na-fatura.md) | Débito em Transações, cartão só na fatura (regime de caixa) e categorias do usuário | Aceita |
| [0015](0015-credenciais-do-meu-pluggy-por-conta.md) | Credenciais do Meu Pluggy por conta e cadastro aberto na Pessoal | Aceita |
