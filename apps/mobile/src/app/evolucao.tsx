import { useState } from 'react';
import { Pressable, Text, View } from 'react-native';

import type { MesDaEvolucao } from '@/api/client';
import { useCategorias, useEvolucao } from '@/api/consultas';
import { Cabecalho } from '@/componentes/blocos';
import { corDaVariacao, GraficoDeLinhas, rotuloDoMes, SERIES, valorDa, variacao, type Serie } from '@/componentes/evolucao';
import { corSuave, Icone, iconeDaCategoria, type NomeIcone } from '@/componentes/icone';
import { Carregando, Cartao, Chips, Grupo, Segmentos, Tela, Texto } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { nomeDoMes } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

const PERIODOS = [
  { id: '3', rotulo: '3 meses' },
  { id: '6', rotulo: '6 meses' },
  { id: '12', rotulo: '12 meses' },
  { id: 'tudo', rotulo: 'Tudo' },
];

/** Quantas categorias aparecem antes do "Ver todas". */
const CATEGORIAS_DE_INICIO = 8;

/**
 * Evolução da conta: a curva de receitas, despesas, dívidas e investimentos nos meses fechados, com o período escolhido;
 * a comparação de dois meses; e, por categoria, onde se gastou ou recebeu mais ou menos.
 */
export default function Evolucao() {
  const c = useCores();
  const evolucao = useEvolucao();
  const { indice } = useCategorias();
  const [periodo, setPeriodo] = useState('6');
  const [series, setSeries] = useState<Serie[]>(['receitas', 'despesas', 'dividas']);
  const [selecionado, setSelecionado] = useState<number | null>(null);
  const [mesA, setMesA] = useState<string | null>(null);
  const [mesB, setMesB] = useState<string | null>(null);
  const [lado, setLado] = useState<'gastos' | 'receitas'>('gastos');
  const [todasAsCategorias, setTodasAsCategorias] = useState(false);

  if (evolucao.isPending) return <Carregando />;
  const todos = evolucao.data ?? [];
  if (todos.length === 0) {
    return (
      <Tela>
        <Cabecalho voltar titulo="Evolução da conta" />
        <Texto fraco>Ainda não há nenhum mês fechado. A evolução aparece a partir do primeiro mês inteiro com o banco conectado.</Texto>
      </Tela>
    );
  }

  const meses = periodo === 'tudo' ? todos : todos.slice(-Number(periodo));
  const sel = selecionado !== null && selecionado < meses.length ? selecionado : meses.length - 1;
  const mesSelecionado = meses[sel];
  // Embaixo do gráfico fica sempre o mês mais recente; tocar em outro mês só muda com quem ele é comparado
  const maisRecente = todos[todos.length - 1];
  const comparado = mesSelecionado === maisRecente ? undefined : mesSelecionado;

  // Na comparação o tempo anda da esquerda para a direita: à esquerda o mês de antes (b), à direita o de depois (a)
  const listaDeMeses = todos.map((m) => m.mes);
  const a = todos.find((m) => m.mes === mesA) ?? todos[todos.length - 1];
  const b = todos.find((m) => m.mes === mesB && m.mes < a.mes) ?? todos[Math.max(0, todos.indexOf(a) - 1)];
  const iA = listaDeMeses.indexOf(a.mes);
  const iB = listaDeMeses.indexOf(b.mes);

  const alternarSerie = (id: string) => {
    const s = id as Serie;
    // Sempre pelo menos uma curva no gráfico
    setSeries((atual) => (atual.includes(s) ? (atual.length > 1 ? atual.filter((x) => x !== s) : atual) : [...atual, s]));
  };

  const categorias = porCategoria(a, b, lado);
  const mostradas = todasAsCategorias ? categorias : categorias.slice(0, CATEGORIAS_DE_INICIO);
  const nomeDaCategoria = (id: string) => (id ? (id === 'fatura-cartao' ? 'Fatura do cartão' : indice.get(id)?.nome ?? id) : 'A classificar');

  return (
    <Tela>
      <Cabecalho voltar titulo="Evolução da conta" sub="Os meses que já fecharam" />

      <Segmentos opcoes={PERIODOS} valor={periodo} onChange={(v) => { setPeriodo(v); setSelecionado(null); }} />
      <Chips rolar opcoes={SERIES.map((s) => ({ id: s.id, rotulo: s.nome, cor: s.cor }))} valor={series} onChange={alternarSerie} />

      <Cartao>
        <GraficoDeLinhas meses={meses} series={series} selecionado={sel} onSelecionar={setSelecionado} />
        <View style={{ gap: 2, paddingTop: 10, borderTopWidth: 1, borderTopColor: c.borda }}>
          <Text style={[fonte('700'), { color: c.texto, fontSize: 15, marginBottom: 2 }]}>{nomeDoMes(maisRecente.mes)}</Text>
          {SERIES.filter((s) => series.includes(s.id)).map((s) => {
            const v = valorDa(maisRecente, s.id);
            const diferenca = comparado ? v - valorDa(comparado, s.id) : 0;
            return (
              <View key={s.id} style={{ flexDirection: 'row', alignItems: 'center', gap: 10, paddingVertical: 4 }}>
                <View style={{ width: 10, height: 10, borderRadius: 3, backgroundColor: s.cor }} />
                <Text style={[fonte('500'), { flex: 1, color: c.texto, fontSize: 14 }]}>{s.id === 'investido' && v < 0 ? 'Resgatou' : s.nome}</Text>
                <Text style={[fonte('700'), { color: c.texto, fontSize: 14 }]}>{formatarReais(Math.abs(v))}</Text>
                {comparado ? (
                  <Text style={[fonte('600'), { color: corDaVariacao(c, diferenca, s.subirEBom), fontSize: 12.5, minWidth: 92, textAlign: 'right' }]}>
                    {variacao(diferenca)}
                  </Text>
                ) : null}
              </View>
            );
          })}
          <Text style={[fonte(), { color: c.apagado, fontSize: 12 }]}>
            {comparado
              ? `Diferença para ${nomeDoMes(comparado.mes).toLowerCase()}. Toque em ${nomeDoMes(maisRecente.mes).toLowerCase()} para tirar a comparação.`
              : 'Toque em outro mês do gráfico para comparar.'}
          </Text>
        </View>
      </Cartao>

      <Grupo titulo="Comparar meses">
        <View style={{ padding: 14, gap: 12 }}>
          <View style={{ flexDirection: 'row', alignItems: 'flex-end', gap: 8 }}>
            <SeletorDaLista rotulo="De" meses={listaDeMeses} valor={b.mes} ate={iA - 1} onChange={setMesB} />
            <Icone nome="arrow-forward" cor={c.apagado} tamanho={16} />
            <SeletorDaLista rotulo="Para" meses={listaDeMeses} valor={a.mes} desde={iB + 1} onChange={setMesA} />
          </View>
          <View style={{ gap: 2 }}>
            {SERIES.map((s) => {
              const v = valorDa(a, s.id);
              const diferenca = v - valorDa(b, s.id);
              return (
                <View key={s.id} style={{ flexDirection: 'row', alignItems: 'center', gap: 10, paddingVertical: 4 }}>
                  <View style={{ width: 10, height: 10, borderRadius: 3, backgroundColor: s.cor }} />
                  <Text style={[fonte('500'), { flex: 1, color: c.texto, fontSize: 14 }]}>{s.nome}</Text>
                  <Text style={[fonte('700'), { color: c.texto, fontSize: 14 }]}>{formatarReais(v)}</Text>
                  <Text style={[fonte('600'), { color: corDaVariacao(c, diferenca, s.subirEBom), fontSize: 12.5, minWidth: 92, textAlign: 'right' }]}>
                    {a.mes === b.mes ? '' : variacao(diferenca)}
                  </Text>
                </View>
              );
            })}
          </View>
        </View>
      </Grupo>

      <Grupo
        titulo="Por categoria"
        nota={
          a.mes === b.mes
            ? 'Escolha dois meses diferentes para comparar.'
            : `De ${nomeDoMes(b.mes).toLowerCase()} para ${nomeDoMes(a.mes).toLowerCase()}, das maiores mudanças para as menores.`
        }>
        <View style={{ padding: 10 }}>
          <Segmentos
            opcoes={[
              { id: 'gastos', rotulo: 'Gastos' },
              { id: 'receitas', rotulo: 'Receitas' },
            ]}
            valor={lado}
            onChange={(v) => setLado(v as 'gastos' | 'receitas')}
          />
        </View>
        {mostradas.map((cat) => {
          const info = cat.id ? indice.get(cat.id) : undefined;
          const cor = info?.cor ?? c.ambar;
          const diferenca = cat.a - cat.b;
          return (
            <View key={cat.id || 'sem'} style={{ flexDirection: 'row', alignItems: 'center', gap: 12, paddingVertical: 11, paddingHorizontal: 14 }}>
              <View style={{ width: 38, height: 38, borderRadius: 11, alignItems: 'center', justifyContent: 'center', backgroundColor: corSuave(cor) }}>
                <Icone nome={cat.id ? iconeDaCategoria(info?.icone) : ('help-circle-outline' as NomeIcone)} cor={cor} tamanho={18} />
              </View>
              <View style={{ flex: 1, minWidth: 0, gap: 1 }}>
                <Text style={[fonte('600'), { color: c.texto, fontSize: 14.5 }]} numberOfLines={1}>
                  {nomeDaCategoria(cat.id)}
                </Text>
                <Text style={[fonte(), { color: c.apagado, fontSize: 12.5 }]}>antes {formatarReais(cat.b)}</Text>
              </View>
              <View style={{ alignItems: 'flex-end', gap: 1 }}>
                <Text style={[fonte('700'), { color: c.texto, fontSize: 14.5 }]}>{formatarReais(cat.a)}</Text>
                <Text style={[fonte('600'), { color: corDaVariacao(c, diferenca, lado === 'receitas'), fontSize: 12.5 }]}>{variacao(diferenca)}</Text>
              </View>
            </View>
          );
        })}
        {categorias.length === 0 ? (
          <Text style={[fonte(), { color: c.apagado, fontSize: 13.5, padding: 14 }]}>Nada nos dois meses.</Text>
        ) : null}
        {categorias.length > CATEGORIAS_DE_INICIO ? (
          <Pressable accessibilityRole="button" onPress={() => setTodasAsCategorias((v) => !v)} style={{ padding: 14 }}>
            <Text style={[fonte('600'), { color: c.link, fontSize: 14 }]}>
              {todasAsCategorias ? 'Ver menos' : `Ver todas as ${categorias.length} categorias`}
            </Text>
          </Pressable>
        ) : null}
      </Grupo>

      <Texto fraco>
        Receitas é tudo o que entrou na conta. Despesas são as contas da vida, serviços, transações e outros. Dívidas é o que foi pago de fatura do cartão,
        parcelas, juros e tarifas no mês. Investimentos é o que foi para a caixinha e os investimentos, menos o que voltou.
      </Texto>
    </Tela>
  );
}

/** As categorias dos dois meses, com o valor em cada um, da maior mudança para a menor. */
function porCategoria(a: MesDaEvolucao, b: MesDaEvolucao, lado: 'gastos' | 'receitas') {
  const lista = (m: MesDaEvolucao) => (lado === 'gastos' ? m.gastosPorCategoria : m.receitasPorCategoria);
  const valores = new Map<string, { a: number; b: number }>();
  for (const cat of lista(a)) valores.set(cat.categoriaId, { a: Number(cat.total), b: 0 });
  for (const cat of lista(b)) valores.set(cat.categoriaId, { a: valores.get(cat.categoriaId)?.a ?? 0, b: Number(cat.total) });
  return [...valores.entries()]
    .map(([id, v]) => ({ id, ...v }))
    .sort((x, y) => Math.abs(y.a - y.b) - Math.abs(x.a - x.b) || y.a - x.a);
}

/** Escolhe um mês entre os que já fecharam, com setas, sem passar de `desde` e `ate` (posições na lista). */
function SeletorDaLista({
  rotulo,
  meses,
  valor,
  desde = 0,
  ate = meses.length - 1,
  onChange,
}: {
  rotulo: string;
  meses: string[];
  valor: string;
  desde?: number;
  ate?: number;
  onChange: (m: string) => void;
}) {
  const c = useCores();
  const i = meses.indexOf(valor);
  const seta = (icone: NomeIcone, descricao: string, destino: number) => {
    const pode = destino >= Math.max(0, desde) && destino <= Math.min(meses.length - 1, ate);
    return (
      <Pressable
        accessibilityRole="button"
        accessibilityLabel={descricao}
        disabled={!pode}
        onPress={() => onChange(meses[destino])}
        hitSlop={6}
        style={{ padding: 6, opacity: pode ? 1 : 0.3 }}>
        <Icone nome={icone} cor={c.texto2} tamanho={16} />
      </Pressable>
    );
  };
  return (
    <View style={{ flex: 1, gap: 4 }}>
      <Text style={[fonte('600'), { color: c.apagado, fontSize: 12 }]}>{rotulo}</Text>
      <View style={{ flexDirection: 'row', alignItems: 'center', backgroundColor: c.input, borderRadius: 12, borderWidth: 1, borderColor: c.borda }}>
        {seta('chevron-back', `${rotulo}: mês anterior`, i - 1)}
        <Text style={[fonte('700'), { flex: 1, textAlign: 'center', color: c.texto, fontSize: 13.5 }]} numberOfLines={1}>
          {rotuloDoMes(valor).replace(/^./, (l) => l.toUpperCase())}
        </Text>
        {seta('chevron-forward', `${rotulo}: próximo mês`, i + 1)}
      </View>
    </View>
  );
}
