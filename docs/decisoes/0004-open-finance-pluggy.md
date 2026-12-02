# 0004 · Open Finance por um agregador regulado (Pluggy)

**Status:** substituída pela [0007](0007-uso-proprio-meu-pluggy.md) · 12/2026

> Continua valendo o motivo de usar um agregador (a seção Contexto) e a interface `IOpenFinanceProvider`. O que mudou: em vez do plano pago, o PragFy usa o Meu Pluggy, gratuito, para uso próprio.

## Contexto
O PragFy precisa ler contas, transações, cartões e empréstimos reais. No Open Finance Brasil, só **instituições autorizadas pelo Banco Central** podem receber dados das APIs dos bancos. Essas instituições ficam cadastradas no Diretório de Participantes e usam os certificados e o padrão FAPI. O Banco Central não fornece dados de clientes.

## Decisão
- **Agregador:** usar a **Pluggy**, que é regulada e oferece:
  - o widget de consentimento (Pluggy Connect);
  - webhooks;
  - transações já categorizadas;
  - mais de 220 instituições;
  - sandbox gratuito.
- **Isolamento:** todo acesso passa por `IOpenFinanceProvider`, para dar para trocar de agregador (Belvo, Klavi, Quanto) sem mexer no resto.
- **Dados abertos do Banco Central** (SGS e taxas de juros por instituição): consumidos direto, porque não exigem autorização.

## Consequências
- **Desenvolvimento:** acontece todo no sandbox, sem custo.
- **Produção:** exige CNPJ e contrato com a Pluggy, com preço negociado.
- **Licença própria do Banco Central:** só faz sentido com escala, pelo capital, compliance e certificação que exige.
