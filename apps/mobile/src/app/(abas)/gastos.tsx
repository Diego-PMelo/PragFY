import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { Pressable, Text, View } from 'react-native';

import type { Transacao } from '@/api/client';
import { useCategorias, useExtrato } from '@/api/consultas';
import { AvisoPendente, Cabecalho } from '@/componentes/blocos';
import { ResumoDoMes, entrouNoMes } from '@/componentes/dinheiro';
import { Icone, corSuave, iconeDaCategoria } from '@/componentes/icone';
import { Aviso, Carregando, Cartao, Chips, Tela, Texto } from '@/componentes/ui';
import { DESTINOS, RAIO, useCores, type IdDestino } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { diaMes, diaPorExtenso, mesAtual, nomeDoMes, somarMeses } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

type Filtro = 'todas' | 'entradas' | IdDestino;

/** Extrato do mês: um resumo curto (a barra de destinos) e a lista por dia, que dá para filtrar por destino. */
export default function Extrato() {
  const cores = useCores();
  const params = useLocalSearchParams<{ destino?: string; mes?: string }>();
  const [mes, setMes] = useState(params.mes ?? mesAtual());
  const [filtro, setFiltro] = useState<Filtro>((params.destino as Filtro) ?? 'todas');
  const extrato = useExtrato(mes);
  const { transferencias } = useCategorias();

  // Vindo do "Ver no extrato" do Início (a aba já pode estar aberta), troca o mês e o destino
  const pedido = `${params.destino ?? ''}|${params.mes ?? ''}`;
  const [ultimoPedido, setUltimoPedido] = useState(pedido);
  if (pedido !== ultimoPedido) {
    setUltimoPedido(pedido);
    if (params.destino) setFiltro(params.destino as Filtro);
    if (params.mes) setMes(params.mes);
  }

  const e = extrato.data;
  const entrou = e ? entrouNoMes(e) : 0;

  const passa = (t: Transacao) => {
    if (filtro === 'todas') return true;
    if (filtro === 'entradas') return t.direcao === 'Entrada' && !transferencias.has(t.categoriaId ?? '');
    if (filtro === 'Investido') return t.categoriaId === 'investimentos';
    return t.destino === filtro;
  };
  const transacoes = (e?.transacoes ?? []).filter(passa);
  // Parcelas do cartão com data futura: o banco já lista, mas só contam quando chegar o dia
  const previstas = transacoes.filter((t) => t.prevista).reverse();
  // Agrupa por dia, na ordem em que a API manda (mais recentes primeiro)
  const porDia = new Map<string, Transacao[]>();
  transacoes
    .filter((t) => !t.prevista)
    .forEach((t) => porDia.set(t.data.slice(0, 10), [...(porDia.get(t.data.slice(0, 10)) ?? []), t]));
  const totalFiltrado =
    filtro === 'todas' ? null : filtro === 'entradas' ? Number(e?.entradas ?? 0) : Number(e?.destinos.find((d) => d.destino === filtro)?.total ?? 0);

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

          <Chips
            opcoes={[
              { id: 'todas', rotulo: 'Todas' },
              { id: 'entradas', rotulo: 'Entradas' },
              ...(['ContasDaVida', 'Escolhas', 'Dividas', 'Investido'] as IdDestino[]).map((id) => ({ id, rotulo: DESTINOS[id].nome })),
            ]}
            valor={filtro}
            onChange={(v) => setFiltro(v as Filtro)}
          />
          {totalFiltrado !== null ? (
            <Texto fraco>
              {filtro === 'entradas' ? 'Entrou' : DESTINOS[filtro as IdDestino].nome}: {formatarReais(Math.abs(totalFiltrado))}
              {entrou > 0 && totalFiltrado > 0 && totalFiltrado <= entrou && filtro !== 'entradas' ? ` · ${Math.round((totalFiltrado / entrou) * 100)}% do que entrou` : ''}
            </Texto>
          ) : null}

          {transacoes.length === 0 ? <Texto fraco>Nenhuma movimentação {filtro === 'todas' ? 'neste mês' : 'aqui neste mês'}.</Texto> : null}

          {previstas.length > 0 ? (
            <View style={{ gap: 8 }}>
              <Text style={[fonte('600'), { color: cores.apagado, fontSize: 12, letterSpacing: 0.8, textTransform: 'uppercase', marginTop: 6 }]}>
                Próximas parcelas · {formatarReais(e.saidasPrevistas)}
              </Text>
              <Texto fraco>Contam no dia em que caírem.</Texto>
              {previstas.map((t) => (
                <ItemTransacao key={t.id} t={t} />
              ))}
            </View>
          ) : null}
          {[...porDia.entries()].map(([dia, lista]) => (
            <View key={dia} style={{ gap: 8 }}>
              <Text style={[fonte('600'), { color: cores.apagado, fontSize: 12, letterSpacing: 0.8, textTransform: 'uppercase', marginTop: 6 }]}>
                {diaPorExtenso(dia)}
              </Text>
              {lista.map((t) => (
                <ItemTransacao key={t.id} t={t} />
              ))}
            </View>
          ))}
        </>
      ) : null}
    </Tela>
  );
}

function ItemTransacao({ t }: { t: Transacao }) {
  const c = useCores();
  const { indice, transferencias } = useCategorias();
  const cat = t.categoriaId ? indice.get(t.categoriaId) : null;
  const entrada = t.direcao === 'Entrada';
  // Caixinha, fatura e entre contas: o dinheiro só mudou de lugar
  const soMudouDeLugar = transferencias.has(t.categoriaId ?? '');
  const neutra = soMudouDeLugar || t.prevista;
  const detalhe = t.prevista ? `cai em ${diaMes(t.data)}` : soMudouDeLugar ? 'entre suas contas' : t.conta;
  const corIcone = cat?.cor ?? c.ambar;
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityHint={cat ? 'Trocar a categoria' : 'Classificar'}
      // Sem categoria vai para "A classificar" (agrupado); com categoria, abre a troca
      onPress={() => router.push(cat ? { pathname: '/transacao/[id]', params: { id: t.id } } : '/classificar')}
      style={{ flexDirection: 'row', alignItems: 'center', gap: 12, padding: 14, backgroundColor: c.cartao, borderColor: c.borda, borderWidth: 1, borderRadius: RAIO }}>
      <View style={{ width: 42, height: 42, borderRadius: 12, backgroundColor: corSuave(corIcone), alignItems: 'center', justifyContent: 'center' }}>
        <Icone nome={cat ? iconeDaCategoria(cat.icone) : 'help-circle-outline'} cor={corIcone} tamanho={20} />
      </View>
      <View style={{ flex: 1, gap: 2 }}>
        <Text style={[fonte('600'), { color: c.texto, fontSize: 15 }]} numberOfLines={1}>
          {t.descricao}
        </Text>
        <Text style={[fonte(), { color: cat ? c.apagado : c.ambar, fontSize: 12.5 }]} numberOfLines={1}>
          {cat ? cat.nome : 'A classificar'} · {detalhe}
        </Text>
      </View>
      <Text style={[fonte('700'), { color: neutra ? c.apagado : entrada ? c.verde : c.texto, fontSize: 15 }]}>
        {soMudouDeLugar ? '' : entrada ? '+ ' : '− '}
        {formatarReais(t.valor)}
      </Text>
    </Pressable>
  );
}
