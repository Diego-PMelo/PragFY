import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';

import type { Transacao } from '@/api/client';
import { useCategorias, useExtrato } from '@/api/consultas';
import { AvisoPendente, Cabecalho } from '@/componentes/blocos';
import { ResumoDoMes, entrouNoMes } from '@/componentes/dinheiro';
import { Icone, corSuave, iconeDaCategoria, type NomeIcone } from '@/componentes/icone';
import { Aviso, Carregando, Cartao, Chips, Grupo, Segmentos, Tela, Texto } from '@/componentes/ui';
import { DESTINOS, useCores, type IdDestino, type Paleta } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { diaMes, mesAtual, nomeDoMes, somarMeses } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

type Direcao = 'Entrada' | 'Saida';

/** As categorias do filtro, na ordem dos chips. */
const CATEGORIAS_DO_FILTRO: IdDestino[] = ['ContasDaVida', 'Servicos', 'Transacoes', 'Outros', 'Dividas', 'Investido'];

/** Pix e TED: as duas categorias de cada (entrada e saída) ficam numa seção só, agrupadas por quem está do outro lado. */
const MEIO_DA_CATEGORIA: Record<string, 'pix' | 'ted'> = { 'pix-entrada': 'pix', 'pix-saida': 'pix', 'ted-entrada': 'ted', 'ted-saida': 'ted' };

/** Nas subcategorias de Serviços, como contar as compras do mesmo serviço. */
const UNIDADE_DO_SERVICO: Record<string, [string, string]> = {
  'delivery-app': ['pedido', 'pedidos'],
  apps: ['corrida', 'corridas'],
  streaming: ['cobrança', 'cobranças'],
  assinaturas: ['cobrança', 'cobranças'],
};

type Secao = {
  chave: string;
  tipo: 'entrada' | 'meio' | 'debito' | 'servico' | 'saida' | 'pendente' | 'cartao' | 'transferencia';
  lista: Transacao[];
};

/**
 * As seções do extrato: as categorias de entrada, Transações (PIX, TED e o débito por categoria), as de Serviços,
 * as outras de saída (o pagamento da fatura entre elas, em Dívidas), o que falta classificar e, no fim, o que não
 * conta no mês: as compras no cartão (contam quando a fatura for paga) e o que só mudou de lugar.
 * Em cada grupo, a de maior total primeiro.
 */
function secoesPorCategoria(transacoes: Transacao[], transferencias: Set<string>): Secao[] {
  const mapa = new Map<string, Secao>();
  for (const t of transacoes) {
    const id = t.categoriaId ?? '';
    const meio = MEIO_DA_CATEGORIA[id];
    const [chave, tipo]: [string, Secao['tipo']] = t.noCartao
      ? ['cartao', 'cartao']
      : meio
        ? [meio, 'meio']
        : !id
          ? ['pendente', 'pendente']
          : t.destino === 'Transacoes'
            ? [`debito:${id}`, 'debito']
            : transferencias.has(id) && !t.destino
              ? [id, 'transferencia']
              : t.direcao === 'Entrada'
                ? [id, 'entrada']
                : t.destino === 'Servicos'
                  ? [id, 'servico']
                  : [id, 'saida'];
    const secao = mapa.get(chave) ?? { chave, tipo, lista: [] };
    secao.lista.push(t);
    mapa.set(chave, secao);
  }
  const ordem: Secao['tipo'][] = ['entrada', 'meio', 'debito', 'servico', 'saida', 'pendente', 'cartao', 'transferencia'];
  const soma = (x: Secao) => x.lista.reduce((v, t) => v + Number(t.valor), 0);
  return [...mapa.values()].sort((a, b) => ordem.indexOf(a.tipo) - ordem.indexOf(b.tipo) || (a.chave === 'pix' ? -1 : b.chave === 'pix' ? 1 : 0) || soma(b) - soma(a));
}

/** "Ver no extrato" do Início: "entradas" vira o sentido; um destino vira a categoria marcada. */
function destinoDoPedido(destino?: string): IdDestino[] {
  return destino && (CATEGORIAS_DO_FILTRO as string[]).includes(destino) ? [destino as IdDestino] : [];
}

/** Se a transação é de uma categoria do filtro. Transações inclui os Pix e as TED que entraram e as compras no débito. */
function naCategoria(t: Transacao, id: IdDestino) {
  if (id === 'Investido') return t.categoriaId === 'investimentos';
  if (id === 'Transacoes') return !t.noCartao && (!!MEIO_DA_CATEGORIA[t.categoriaId ?? ''] || t.destino === 'Transacoes');
  return t.destino === id;
}

/**
 * Extrato do mês: um resumo curto (a barra de destinos) e as transações por categoria. O filtro tem duas camadas:
 * o sentido (Entradas ou Saídas; nenhum = os dois) e as categorias (várias ou nenhuma = todas).
 */
export default function Extrato() {
  const cores = useCores();
  const params = useLocalSearchParams<{ destino?: string; mes?: string }>();
  const [mes, setMes] = useState(params.mes ?? mesAtual());
  // Duas camadas: o sentido (nenhum = os dois) e as categorias (nenhuma = todas)
  const [direcao, setDirecao] = useState<Direcao | null>(params.destino === 'entradas' ? 'Entrada' : null);
  const [categorias, setCategorias] = useState<IdDestino[]>(destinoDoPedido(params.destino));
  const extrato = useExtrato(mes);
  const { transferencias } = useCategorias();

  // Vindo do "Ver no extrato" do Início (a aba já pode estar aberta), troca o mês e o filtro
  const pedido = `${params.destino ?? ''}|${params.mes ?? ''}`;
  const [ultimoPedido, setUltimoPedido] = useState(pedido);
  if (pedido !== ultimoPedido) {
    setUltimoPedido(pedido);
    if (params.destino) {
      setDirecao(params.destino === 'entradas' ? 'Entrada' : null);
      setCategorias(destinoDoPedido(params.destino));
    }
    if (params.mes) setMes(params.mes);
  }

  const e = extrato.data;
  const entrou = e ? entrouNoMes(e) : 0;

  // Entrada é o que entrou na conta: o crédito no cartão (estorno, pagamento recebido) não conta
  const passaNoSentido = (t: Transacao) => !direcao || (direcao === 'Entrada' ? t.direcao === 'Entrada' && !t.noCartao : t.direcao === 'Saida');
  const passaNaCategoria = (t: Transacao) => categorias.length === 0 || categorias.some((id) => naCategoria(t, id));
  const transacoes = (e?.transacoes ?? []).filter((t) => passaNoSentido(t) && passaNaCategoria(t));
  const filtrando = direcao !== null || categorias.length > 0;
  // O total do que aparece: só o que conta no mês (sem o que só mudou de lugar, o cartão e as parcelas futuras)
  const contadas = transacoes.filter((t) => !t.prevista && !t.noCartao);
  const entrouFiltrado = contadas
    .filter((t) => t.direcao === 'Entrada' && !transferencias.has(t.categoriaId ?? ''))
    .reduce((v, t) => v + Number(t.valor), 0);
  const saiuFiltrado = contadas.filter((t) => t.direcao === 'Saida' && !!t.destino).reduce((v, t) => v + Number(t.valor), 0);
  const resumoDoFiltro =
    [
      direcao !== 'Saida' && entrouFiltrado > 0 ? `Entrou ${formatarReais(entrouFiltrado)}` : null,
      direcao !== 'Entrada' && saiuFiltrado > 0
        ? `Saiu ${formatarReais(saiuFiltrado)}${entrou > 0 && saiuFiltrado <= entrou ? ` · ${Math.round((saiuFiltrado / entrou) * 100)}% do que entrou` : ''}`
        : null,
    ]
      .filter(Boolean)
      .join('  ·  ') || 'Nada que conte no mês';
  const alternar = (id: IdDestino) => setCategorias((atuais) => (atuais.includes(id) ? atuais.filter((x) => x !== id) : [...atuais, id]));
  // Parcelas do cartão com data futura: o banco já lista, mas só contam quando chegar o dia
  const previstas = transacoes.filter((t) => t.prevista).reverse();
  // Por categoria; dentro de cada uma, na ordem em que a API manda (mais recentes primeiro)
  const secoes = secoesPorCategoria(
    transacoes.filter((t) => !t.prevista),
    transferencias,
  );

  return (
    <Tela>
      <Cabecalho
        titulo="Extrato"
        direita={
          <View style={{ flexDirection: 'row', alignItems: 'center', backgroundColor: cores.cartao, borderColor: cores.borda, borderWidth: 1, borderRadius: 999 }}>
            <Pressable accessibilityRole="button" accessibilityLabel="Mês anterior" onPress={() => setMes(somarMeses(mes, -1))} hitSlop={6} style={{ padding: 9 }}>
              <Icone nome="chevron-back" cor={cores.texto2} tamanho={16} />
            </Pressable>
            <Text style={[fonte('600'), { color: cores.texto, fontSize: 14 }]}>{nomeDoMes(mes).replace(' de ', ' ')}</Text>
            <Pressable accessibilityRole="button" accessibilityLabel="Próximo mês" onPress={() => setMes(somarMeses(mes, 1))} hitSlop={6} style={{ padding: 9 }}>
              <Icone nome="chevron-forward" cor={cores.texto2} tamanho={16} />
            </Pressable>
          </View>
        }
      />

      {extrato.isPending ? <Carregando /> : null}
      {extrato.isError ? <Aviso>Não foi possível carregar o extrato: {extrato.error.message}</Aviso> : null}

      {e ? (
        <>
          {Number(e.pendentes) > 0 ? (
            <AvisoPendente
              icone="pricetag-outline"
              titulo={`${e.pendentes} ${Number(e.pendentes) === 1 ? 'transação' : 'transações'} para classificar`}
              texto="O PragFy não reconheceu. Toque para dizer o que é."
              onPress={() => router.push('/classificar')}
            />
          ) : null}

          <Cartao>
            <ResumoDoMes key={mes} extrato={e} mes={mes} compacto />
          </Cartao>

          {/* Filtro em duas camadas: o sentido (Tudo = os dois) e as categorias (nenhuma = todas) */}
          <View style={{ gap: 10, marginTop: 4 }}>
            <Segmentos
              opcoes={[
                { id: '', rotulo: 'Tudo' },
                { id: 'Entrada', rotulo: 'Entradas' },
                { id: 'Saida', rotulo: 'Saídas' },
              ]}
              valor={direcao ?? ''}
              onChange={(v) => setDirecao(v ? (v as Direcao) : null)}
            />
            <Chips
              rolar
              opcoes={CATEGORIAS_DO_FILTRO.map((id) => ({ id, rotulo: DESTINOS[id].nome, cor: DESTINOS[id].cor }))}
              valor={categorias}
              onChange={(v) => alternar(v as IdDestino)}
            />
            {filtrando ? (
              <View style={{ flexDirection: 'row', alignItems: 'center', gap: 10, paddingHorizontal: 2 }}>
                <Text style={[fonte('500'), { flex: 1, color: cores.texto2, fontSize: 13 }]}>{resumoDoFiltro}</Text>
                <Pressable
                  accessibilityRole="button"
                  accessibilityLabel="Limpar o filtro"
                  onPress={() => {
                    setDirecao(null);
                    setCategorias([]);
                  }}
                  hitSlop={8}>
                  <Text style={[fonte('600'), { color: cores.link, fontSize: 13 }]}>Limpar</Text>
                </Pressable>
              </View>
            ) : null}
          </View>

          {transacoes.length === 0 ? <Texto fraco>Nenhuma movimentação {filtrando ? 'aqui neste mês' : 'neste mês'}.</Texto> : null}

          {previstas.length > 0 ? (
            <Grupo titulo="Próximas parcelas" total={formatarReais(e.saidasPrevistas)} nota="Contam no dia em que caírem.">
              {previstas.map((t) => (
                <ItemTransacao key={t.id} t={t} />
              ))}
            </Grupo>
          ) : null}
          {secoes.map((secao) => (
            <SecaoDoExtrato key={secao.chave} secao={secao} />
          ))}
        </>
      ) : null}
    </Tela>
  );
}

/**
 * Uma categoria do extrato: o nome e o total; embaixo, as transações. Em Pix e TED, uma linha por pessoa ou empresa
 * e sentido; em Serviços, uma linha por serviço (iFood, Uber...).
 */
function SecaoDoExtrato({ secao }: { secao: Secao }) {
  const c = useCores();
  const { indice } = useCategorias();
  const primeira = secao.lista[0];
  const cat = primeira.categoriaId ? indice.get(primeira.categoriaId) : null;
  const titulo =
    secao.tipo === 'pendente'
      ? 'A classificar'
      : secao.tipo === 'cartao'
        ? 'No cartão · vai para a fatura'
        : secao.tipo === 'debito'
          ? `Débito · ${cat?.nome ?? 'Outros'}`
          : (cat?.nome ?? 'Outros');
  const entrou = secao.lista.filter((t) => t.direcao === 'Entrada').reduce((v, t) => v + Number(t.valor), 0);
  const saiu = secao.lista.filter((t) => t.direcao === 'Saida').reduce((v, t) => v + Number(t.valor), 0);
  const totais = [entrou > 0 ? `+ ${formatarReais(entrou)}` : null, saiu > 0 ? `− ${formatarReais(saiu)}` : null].filter(Boolean).join('  ');

  // Pix e TED: junta por quem está do outro lado e pelo sentido (o que mandou e o que recebeu, separados).
  // Nas outras seções (Serviços, Contas da vida, débito, cartão...): pelo serviço ou pelo nome na tela ("BISTEK" duas vezes
  // vira uma linha com a soma). O que falta classificar fica uma por uma, porque cada uma abre a classificação.
  const agrupa = secao.tipo !== 'pendente';
  const grupos = new Map<string, Transacao[]>();
  if (agrupa)
    for (const t of secao.lista) {
      const chave = secao.tipo === 'meio' ? `${t.chaveContraparte ?? ''}|${t.direcao}` : `${t.servico ?? chaveDoNome(t.descricao)}|${t.direcao}`;
      grupos.set(chave, [...(grupos.get(chave) ?? []), t]);
    }
  // Entre contas, caixinha e compra no cartão: sem sinal e em cinza, como na linha sozinha
  const neutra = secao.tipo === 'transferencia' || secao.tipo === 'cartao';
  const somar = (l: Transacao[]) => l.reduce((v, t) => v + Number(t.valor), 0);
  const quantos = (n: number) => {
    if (secao.tipo === 'meio') return `${n} ${secao.chave === 'pix' ? 'Pix' : 'TED'}`;
    const [um, varios] =
      UNIDADE_DO_SERVICO[primeira.categoriaId ?? ''] ??
      (secao.tipo === 'entrada' ? ['entrada', 'entradas'] : secao.tipo === 'saida' || secao.tipo === 'transferencia' ? ['lançamento', 'lançamentos'] : ['compra', 'compras']);
    return `${n} ${n === 1 ? um : varios}`;
  };

  return (
    <Grupo
      titulo={titulo}
      alerta={secao.tipo === 'pendente'}
      total={secao.tipo === 'transferencia' ? formatarReais(entrou + saiu) : totais}
      nota={
        secao.tipo === 'cartao' ? (
          <>
            Ainda não saiu da conta: entra no Saiu quando a fatura for paga.{' '}
            <Text accessibilityRole="link" onPress={() => router.push('/fatura')} style={[fonte('600'), { color: c.link }]}>
              Ver a fatura
            </Text>
          </>
        ) : undefined
      }>
      {agrupa
        ? [...grupos.entries()]
            .sort((a, b) => somar(b[1]) - somar(a[1]))
            .map(([chave, lista]) =>
              secao.tipo === 'meio' ? (
                <GrupoDaSecao
                  key={chave}
                  lista={lista}
                  nome={lista[0].contraparte ?? 'Sem nome'}
                  quantidade={quantos(lista.length)}
                  porPessoa
                />
              ) : lista.length === 1 ? (
                // Uma só: a linha de sempre (com o detalhe dela e o toque que abre a fatura paga, por exemplo)
                <ItemTransacao key={chave} t={lista[0]} />
              ) : (
                <GrupoDaSecao
                  key={chave}
                  lista={lista}
                  nome={lista[0].servico ?? lista[0].descricao}
                  quantidade={quantos(lista.length)}
                  icone={iconeDaCategoria((lista[0].categoriaId ? indice.get(lista[0].categoriaId) : cat)?.icone)}
                  cor={(lista[0].categoriaId ? indice.get(lista[0].categoriaId) : cat)?.cor ?? DESTINOS.Servicos.cor}
                  neutra={neutra}
                />
              ),
            )
        : secao.lista.map((t) => <ItemTransacao key={t.id} t={t} />)}
    </Grupo>
  );
}

/**
 * As transações do mês com a mesma pessoa ou empresa (Pix e TED, num sentido) ou com o mesmo serviço (iFood, Uber...):
 * uma linha com a soma, que abre em cada uma.
 */
function GrupoDaSecao({
  lista,
  nome,
  quantidade,
  porPessoa = false,
  icone,
  cor: corDoServico,
  neutra = false,
}: {
  lista: Transacao[];
  nome: string;
  quantidade: string;
  /** Pix e TED: seta para cima ou para baixo e "Mandou"/"Recebeu". */
  porPessoa?: boolean;
  icone?: NomeIcone;
  cor?: string;
  /** Não conta no mês (entre contas, caixinha, compra no cartão): valor em cinza e sem sinal. */
  neutra?: boolean;
}) {
  const c = useCores();
  const [aberto, setAberto] = useState(false);
  const s = estilosDaLinha(c);
  const entrada = lista[0].direcao === 'Entrada';
  const soma = lista.reduce((v, t) => v + Number(t.valor), 0);
  const cor = entrada && !neutra ? c.verde : (corDoServico ?? DESTINOS.Transacoes.cor);
  const corDoValor = neutra ? c.apagado : entrada ? c.verde : c.texto;
  const sinal = neutra ? '' : entrada ? '+ ' : '− ';
  const sentido = porPessoa ? (entrada ? 'Recebeu' : 'Mandou') : null;
  return (
    <View>
      <Pressable
        accessibilityRole="button"
        accessibilityState={{ expanded: aberto }}
        accessibilityLabel={`${porPessoa ? (entrada ? 'Recebeu de ' : 'Mandou para ') : ''}${nome}: ${quantidade}, ${formatarReais(soma)}`}
        onPress={() => setAberto(!aberto)}
        style={({ pressed }) => [s.linha, pressed ? { backgroundColor: c.elevado } : null]}>
        <View style={[s.icone, { backgroundColor: corSuave(cor) }]}>
          <Icone nome={porPessoa || !icone ? (entrada ? 'arrow-down' : 'arrow-up') : icone} cor={cor} tamanho={18} />
        </View>
        <View style={{ flex: 1, gap: 2 }}>
          <Text style={s.nome} numberOfLines={1}>
            {nome}
          </Text>
          <Text style={s.detalhe} numberOfLines={1}>
            {sentido ? `${sentido} · ${quantidade}` : quantidade}
          </Text>
        </View>
        <Text style={[s.valor, { color: corDoValor }]}>
          {sinal}
          {formatarReais(soma)}
        </Text>
        <Icone nome={aberto ? 'chevron-up' : 'chevron-down'} cor={c.apagado} tamanho={14} />
      </Pressable>
      {aberto ? (
        <View style={{ backgroundColor: c.elevado, paddingVertical: 4 }}>
          {lista.map((t) => (
            <Pressable
              key={t.id}
              accessibilityRole="button"
              accessibilityHint={t.categoriaId === 'fatura-cartao' && t.destino === 'Dividas' ? 'Ver os itens da fatura' : 'Trocar a categoria'}
              onPress={() => router.push(aoTocar(t))}
              style={({ pressed }) => [{ flexDirection: 'row', alignItems: 'center', gap: 10, paddingVertical: 9, paddingLeft: 64, paddingRight: 14 }, pressed ? { opacity: 0.7 } : null]}>
              <Text style={[fonte('500'), { width: 44, color: c.texto2, fontSize: 13 }]}>{diaMes(t.data)}</Text>
              <Text style={[fonte(), { flex: 1, color: c.apagado, fontSize: 13 }]} numberOfLines={1}>
                {t.conta}
              </Text>
              <Text style={[fonte('600'), { color: corDoValor, fontSize: 14 }]}>
                {sinal}
                {formatarReais(t.valor)}
              </Text>
              <Icone nome="chevron-forward" cor={c.apagado} tamanho={14} />
            </Pressable>
          ))}
        </View>
      ) : null}
    </View>
  );
}

/** Sem categoria vai para "A classificar" (agrupado); com categoria, abre a troca; o pagamento da fatura abre a fatura que ele quitou. */
function aoTocar(t: Transacao) {
  if (t.categoriaId === 'fatura-cartao' && t.destino === 'Dividas') return { pathname: '/fatura-paga/[id]' as const, params: { id: t.id } };
  if (t.categoriaId) return { pathname: '/transacao/[id]' as const, params: { id: t.id } };
  return '/classificar' as const;
}

/** O nome na tela sem caixa, acentos e números: "Bistek Supermercados 12" e "BISTEK SUPERMERCADOS" juntam. */
function chaveDoNome(nome: string) {
  return nome
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .replace(/[^a-z]+/g, ' ')
    .trim();
}

function ItemTransacao({ t }: { t: Transacao }) {
  const c = useCores();
  const { indice, transferencias } = useCategorias();
  const s = estilosDaLinha(c);
  const cat = t.categoriaId ? indice.get(t.categoriaId) : null;
  const entrada = t.direcao === 'Entrada';
  // Caixinha e entre contas: o dinheiro só mudou de lugar. O pagamento da fatura saiu de verdade (vai para Dívidas)
  const soMudouDeLugar = transferencias.has(t.categoriaId ?? '') && !t.destino && !t.noCartao;
  const pagamentoDaFatura = t.categoriaId === 'fatura-cartao' && t.destino === 'Dividas';
  // A compra no cartão só sai da conta quando a fatura for paga
  const neutra = soMudouDeLugar || t.prevista || t.noCartao;
  const detalhe = t.prevista
    ? `cai em ${diaMes(t.data)}`
    : t.noCartao
      ? `${diaMes(t.data)} · ${t.servico ?? cat?.nome ?? 'a classificar'}`
      : pagamentoDaFatura
        ? `${diaMes(t.data)} · toque para ver o que ela tinha`
        : `${diaMes(t.data)} · ${soMudouDeLugar ? 'entre suas contas' : t.conta}`;
  const corIcone = cat?.cor ?? c.ambar;
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityHint={pagamentoDaFatura ? 'Ver os itens da fatura' : cat ? 'Trocar a categoria' : 'Classificar'}
      onPress={() => router.push(aoTocar(t))}
      style={({ pressed }) => [s.linha, pressed ? { backgroundColor: c.elevado } : null]}>
      <View style={[s.icone, { backgroundColor: corSuave(corIcone) }]}>
        <Icone nome={cat ? iconeDaCategoria(cat.icone) : 'help-circle-outline'} cor={corIcone} tamanho={18} />
      </View>
      <View style={{ flex: 1, gap: 2 }}>
        <Text style={s.nome} numberOfLines={1}>
          {t.descricao}
        </Text>
        <Text style={[s.detalhe, cat ? null : { color: c.ambar }]} numberOfLines={1}>
          {t.prevista ? `${cat ? cat.nome : 'A classificar'} · ` : ''}
          {detalhe}
        </Text>
      </View>
      <Text style={[s.valor, { color: neutra ? c.apagado : entrada ? c.verde : c.texto }]}>
        {soMudouDeLugar ? '' : entrada ? '+ ' : '− '}
        {formatarReais(t.valor)}
      </Text>
    </Pressable>
  );
}

/** A linha de uma transação ou de um grupo, dentro do cartão da seção. */
const estilosDaLinha = (c: Paleta) =>
  StyleSheet.create({
    linha: { flexDirection: 'row', alignItems: 'center', gap: 12, paddingVertical: 12, paddingHorizontal: 14 },
    icone: { width: 38, height: 38, borderRadius: 11, alignItems: 'center', justifyContent: 'center' },
    nome: { ...fonte('600'), color: c.texto, fontSize: 14.5 },
    detalhe: { ...fonte(), color: c.apagado, fontSize: 12.5 },
    valor: { ...fonte('700'), fontSize: 14.5 },
  });
