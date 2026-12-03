# 0012 · Transações (PIX e TED), extrato por categoria e empréstimo como entrada

**Status:** aceita · 12/2026

## Contexto
Com os destinos da [ADR 0011](0011-destinos-do-dinheiro.md), sobraram três problemas no uso real:
- **Escolhas misturava coisas diferentes.** O Pix para pessoas caía lá, junto com delivery e assinaturas. O Pix para empresas caía na categoria do estabelecimento, quando a Pluggy sabia qual era, e em pendente quando não sabia.
- **O extrato era uma lista por data.** Para saber quanto foi para uma pessoa no mês, era preciso somar à mão.
- **O dinheiro do empréstimo ficava à parte.** Ele entrava como transferência, numa linha "Empréstimo" fora do Entrou. Quando o dono pegava um empréstimo para repassar a alguém, o Pix do repasse saía como gasto e o crédito não entrava, e o mês parecia no vermelho.

A primeira ideia foi um **"acerto com pessoas"**: ligar o Pix do repasse ao empréstimo e os Pix que voltavam às parcelas. Ela foi descartada: exige adivinhar a intenção de cada Pix, erra com valores parecidos (o próprio financiamento do dono foi confundido com um repasse) e exige explicar na tela por que um Pix "não conta".

## Decisão
1. **Um destino novo, Transações,** entre Escolhas e Dívidas, com "Transações (PIX)" e "Transações (TED)".
   - **Todo Pix vai para PIX,** de pessoa ou de empresa, nos dois sentidos. O mesmo vale para TED, DOC e TEF em TED.
   - **Ficam de fora:** o Pix para a própria conta ("Entre suas contas"), a fatura, a caixinha, o reembolso via Pix e a entrada que o banco já reconhece como salário ou benefício.
   - O meio e o nome do outro lado vêm do `paymentData` da Pluggy. Sem ele, vêm da descrição, e "Transferência enviada/recebida" sem o meio conta como Pix.
   - Escolhas continua como está. O que entra lá vai ser revisto depois.
2. **O extrato em seções por categoria,** com o total de cada uma. Em PIX e TED, as transações com a mesma pessoa ou empresa viram uma linha por sentido, com a soma e a quantidade, e tocar abre cada uma.
3. **O dinheiro do empréstimo é entrada,** na categoria "Empréstimo" (receita marcada `ForaDoPlano`).
   - Ele conta no Entrou do mês, e o saldo devedor aparece em Dívidas.
   - Só as parcelas contam como saída, quando caem.
   - Fica fora do mês típico do plano, porque não é renda.
   - O crédito é reconhecido sozinho quando bate com um contrato do `/loans`: até 3 dias da data e entre 90% e 100% do valor contratado.
4. **Sem acerto com pessoas.** O que o dono faz com o dinheiro do empréstimo é só mais uma saída, em Transações.

## Consequências
- **Pix para empresas sai das categorias de gasto** (delivery, assinaturas, mercado). O dono vê o total que pagou por Pix, mas o "com o quê" fica no nome da contraparte. Uma regra com "lembrar" volta a categoria, se ele quiser.
- **O Entrou de um mês com empréstimo fica alto,** e o Saiu também, quando o dinheiro é repassado. A conta fecha, como numa planilha.
- **O reconhecimento automático depende da Pluggy** mandar a data e o valor do contrato. Sem eles, vale a descrição ou uma regra do usuário ("Crédito em conta" → Empréstimo).
- **Dados antigos:** a primeira sincronização depois desta versão busca de novo os 12 meses (`VersaoDosDados`), para preencher o meio e a contraparte.
- **A migration move** as transações e as regras de "Transferências para/de pessoas" para PIX e apaga as categorias antigas. "Férias e 13º" vira duas rendas extras, e "FGTS" vira "Saque-aniversário (FGTS)".
