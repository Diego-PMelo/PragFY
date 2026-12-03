# 0011 · O app organizado pelos destinos do dinheiro

**Status:** aceita · 12/2026

## Contexto
O app cresceu por ajustes, e cada ajuste trouxe mais um número ou cartão:
- **O mesmo valor aparecia em vários lugares, com nomes diferentes:** Resultado, Sobra, Saldos, Guardou.
- **A transação tinha classificações demais, que se cruzavam:** 29 categorias, 5 grupos, natureza (fixo/variável/fora do padrão) e prevista/pendente.
- **A conta não fechava como numa planilha.** O "Saiu" deixava de fora a caixinha e a fatura, e por isso precisava de um parágrafo de explicação.

Quem controla o dinheiro em papel ou planilha quer saber por onde ele passou, para onde foi e quanto isso pesa no que entrou. Isso vale para o dono do PragFy e para o público da edição Comercial.

Referências:
- **Copilot Money:** entrou, gastou e o líquido do mês.
- **Monarch:** a renda dividida em grupos, que se abrem nas categorias, e o patrimônio numa visão própria.
- **Regra 50/30/20:** necessidades, desejos e futuro, em % do que entra.

## Decisão
1. **O mês em três linhas:**
   - **Entrou.**
   - **Saiu:** só o que saiu da conta para gastos, dividido em Contas da vida, Escolhas e Dívidas. Cada um mostra o % do que entrou, e as categorias viram o 2º nível.
   - **Investido:** caixinha e investimentos. Não é gasto.

   O que ficou na conta não aparece no mês real: com dinheiro de meses anteriores, esse número não ajuda a ler o mês.
2. **O mês real e o mês normal do plano** usam os mesmos destinos, as mesmas cores e a mesma barra.
3. **Saldo e dívidas, separados do mês:**
   - O Início abre com o saldo na conta, e o investido (caixinha incluída) numa linha menor.
   - O cartão "Dívidas" lista cada empréstimo e o limite usado do cartão, com a fatura atual separada das parcelas futuras. Um total só, chamado de "fatura", confundia: o banco informa o limite usado, que já inclui parcelas de meses seguintes.
   - Por dentro, a parte guardada (poupança e renda fixa bancária) é a reserva do plano.
4. **Cada aba responde uma pergunta:**
   - Início: o saldo, o mês (com setas para trocar), as dívidas e a fase do plano.
   - Extrato: o que aconteceu, com filtro por destino.
   - Plano: o que fazer.
   - Conta.
5. **Fixo, variável e fora do padrão continuam no cálculo do plano,** mas saem da lista de transações. A correção fica recolhida na tela da transação.

## Consequências
- **Cada número aparece uma vez por tela,** com um nome só.
- **O mapeamento é um teste:** o que entra em cada destino vem do grupo da categoria, e o teste falha se uma categoria de gasto ficar sem destino.
- **Classificar entre guardado e investido** depende do tipo que o banco informa. Renda fixa bancária conta como guardado mesmo com prazo longo.
- **Empréstimos repassados a outra pessoa** apareciam como Escolhas (Pix para pessoas). A [ADR 0012](0012-transacoes-pix-ted-e-emprestimo.md) passou o Pix e a TED para um destino próprio e o dinheiro do empréstimo para o Entrou.
