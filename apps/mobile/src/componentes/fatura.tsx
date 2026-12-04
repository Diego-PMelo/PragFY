import { router } from 'expo-router';
import { useState } from 'react';
import { Pressable, Text, View } from 'react-native';

import type { ComprasDaCategoria, Fatura, LancamentoDaFatura } from '@/api/client';
import { useCategorias } from '@/api/consultas';
import { Icone, corSuave, iconeDaCategoria } from '@/componentes/icone';
import { Cartao, Texto } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { diaMes } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

const SITUACAO: Record<string, string> = { Paga: 'paga', NestaFatura: 'nesta fatura', Proxima: 'próxima' };

/**
 * Uma fatura do cartão: o total, os fixos (assinaturas) e as compras agrupadas por categoria.
 * Na aberta, `varios` põe o nome do cartão; na paga (`f.pagaEm`), o topo diz quando saiu da conta.
 */
export function FaturaDoCartao({ f, varios = false }: { f: Fatura; varios?: boolean }) {
  const c = useCores();
  const futuras = Number(f.parcelasFuturas);
  const outros = Number(f.outros);
  const paga = !!f.pagaEm;
  const fechada = !paga && !!f.fechada;
  const naProxima = Number(f.naProximaFatura ?? 0);
  const datas = paga || fechada
    ? `Compras de ${diaMes(f.inicio)} a ${diaMes(somarDia(f.fechamento, -1))}`
    : [`fecha em ${diaMes(f.fechamento)}`, f.vencimento ? `vence em ${diaMes(f.vencimento)}` : null].filter(Boolean).join(' · ');
  const rotulo = paga
    ? `Paga em ${diaMes(f.pagaEm!)}`
    : fechada
      ? `Fechou em ${diaMes(f.fechamento)}${f.vencimento ? ` · vence em ${diaMes(f.vencimento)}` : ''}`
      : 'Fatura atual';
  return (
    <>
      <Cartao>
        <Text style={[fonte(), { color: c.texto2, fontSize: 13.5 }]}>{varios || paga ? `${rotulo} · ${f.cartao}` : rotulo}</Text>
        <Text style={[fonte('800'), { color: c.texto, fontSize: 28, letterSpacing: -0.4 }]}>{formatarReais(f.faturaAtual)}</Text>
        <Text style={[fonte(), { color: c.texto2, fontSize: 13.5 }]}>
          {f.cicloEstimado && !paga && !fechada ? `Pelas datas das faturas passadas, ${datas} (aproximado)` : datas.charAt(0).toUpperCase() + datas.slice(1)}
        </Text>
        {paga ? (
          <Text style={[fonte(), { color: c.apagado, fontSize: 13 }]}>Cada compra entrou no Saiu só agora, junto com o pagamento da fatura.</Text>
        ) : null}
        {fechada && naProxima > 0 ? (
          <Text style={[fonte(), { color: c.apagado, fontSize: 13 }]}>+ {formatarReais(naProxima)} já na próxima fatura</Text>
        ) : null}
        {futuras > 0 && !paga ? (
          <Text style={[fonte(), { color: c.apagado, fontSize: 13 }]}>+ {formatarReais(futuras)} em parcelas das próximas faturas</Text>
        ) : null}
      </Cartao>

      <Grupo titulo="Fixos (assinaturas)" total={f.totalFixos} vazio="Nenhuma assinatura ou gasto fixo nesta fatura." itens={f.fixos} />
      <Grupo titulo="Compras" total={f.totalCompras} vazio="Nenhuma compra nesta fatura." itens={f.compras} porCategoria={f.comprasPorCategoria ?? undefined}>
        {outros !== 0 ? (
          <View style={{ flexDirection: 'row', alignItems: 'center', gap: 10, paddingTop: 6, borderTopWidth: 1, borderTopColor: c.borda }}>
            <View style={{ flex: 1, gap: 1 }}>
              <Text style={[fonte('500'), { color: c.texto, fontSize: 14 }]}>Outros lançamentos</Text>
              <Text style={[fonte(), { color: c.apagado, fontSize: 12.5 }]}>
                {outros > 0
                  ? 'O banco conta mais do que os lançamentos deste ciclo: saldo de fatura anterior, juros ou um lançamento que ainda não chegou'
                  : 'O banco conta menos do que os lançamentos deste ciclo: um pagamento adiantado ou um crédito'}
              </Text>
            </View>
            <Text style={[fonte('600'), { color: c.texto, fontSize: 14 }]}>
              {outros < 0 ? '− ' : ''}
              {formatarReais(Math.abs(outros))}
            </Text>
          </View>
        ) : null}
      </Grupo>
    </>
  );
}

function Grupo({
  titulo,
  total,
  vazio,
  itens,
  porCategoria,
  children,
}: {
  titulo: string;
  total?: number | string;
  vazio: string;
  itens: LancamentoDaFatura[];
  /** As compras agrupadas por categoria, com o total de cada uma. */
  porCategoria?: ComprasDaCategoria[];
  children?: React.ReactNode;
}) {
  const c = useCores();
  return (
    <Cartao>
      <View style={{ flexDirection: 'row', alignItems: 'center' }}>
        <Text style={[fonte('700'), { flex: 1, color: c.texto, fontSize: 15 }]}>{titulo}</Text>
        {itens.length > 0 ? <Text style={[fonte('700'), { color: c.texto, fontSize: 15 }]}>{formatarReais(total ?? 0)}</Text> : null}
      </View>
      {itens.length === 0 ? <Texto fraco>{vazio}</Texto> : null}
      {porCategoria && porCategoria.length > 0
        ? porCategoria.map((g) => <CategoriaDaFatura key={g.categoriaId ?? 'sem'} g={g} />)
        : itens.map((l) => <Lancamento key={l.transacaoId} l={l} />)}
      {children}
    </Cartao>
  );
}

/** Uma categoria das compras: o nome e o total; embaixo, as compras dela. */
function CategoriaDaFatura({ g }: { g: ComprasDaCategoria }) {
  const c = useCores();
  const { indice } = useCategorias();
  const cat = g.categoriaId ? indice.get(g.categoriaId) : undefined;
  return (
    <View style={{ gap: 6, paddingTop: 4 }}>
      <View style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
        <Text style={[fonte('600'), { flex: 1, color: cat ? c.apagado : c.ambar, fontSize: 12, letterSpacing: 0.8, textTransform: 'uppercase' }]} numberOfLines={1}>
          {cat?.nome ?? 'A classificar'}
        </Text>
        <Text style={[fonte('600'), { color: c.apagado, fontSize: 12.5 }]}>{formatarReais(g.total)}</Text>
      </View>
      {g.itens.map((l) => (
        <Lancamento key={l.transacaoId} l={l} noGrupo />
      ))}
    </View>
  );
}

/** Uma linha da fatura. A compra parcelada abre as parcelas aqui mesmo; a à vista abre a transação. */
function Lancamento({ l, noGrupo = false }: { l: LancamentoDaFatura; /** Já embaixo do nome da categoria: não repete. */ noGrupo?: boolean }) {
  const c = useCores();
  const { indice } = useCategorias();
  const [aberto, setAberto] = useState(false);
  const cat = l.categoriaId ? indice.get(l.categoriaId) : undefined;
  const cor = cat?.cor ?? c.ambar;
  const estorno = l.direcao === 'Entrada';
  const p = l.parcelas;
  // A parcela vem antes: a descrição longa é cortada no fim da linha
  const sub = [diaMes(l.data), p ? `parcela ${p.atual}/${p.total}` : l.servico ? l.descricao : noGrupo ? null : cat?.nome].filter(Boolean).join(' · ');

  return (
    <View style={{ gap: 6 }}>
      <Pressable
        accessibilityRole="button"
        accessibilityState={p ? { expanded: aberto } : undefined}
        accessibilityLabel={`${l.servico ?? l.descricao}, ${formatarReais(l.valor)}${p ? `, parcela ${p.atual} de ${p.total}. Ver parcelas` : ''}`}
        onPress={() => (p ? setAberto((v) => !v) : router.push({ pathname: '/transacao/[id]', params: { id: l.transacaoId } }))}
        style={({ pressed }) => ({ flexDirection: 'row', alignItems: 'center', gap: 10, paddingVertical: 2, opacity: pressed ? 0.6 : 1 })}>
        <View style={{ width: 34, height: 34, borderRadius: 10, backgroundColor: corSuave(cor), alignItems: 'center', justifyContent: 'center' }}>
          <Icone nome={cat ? iconeDaCategoria(cat.icone) : 'help-circle-outline'} cor={cor} tamanho={16} />
        </View>
        <View style={{ flex: 1, minWidth: 0, gap: 1 }}>
          <Text style={[fonte('500'), { color: c.texto, fontSize: 14 }]} numberOfLines={1}>
            {l.servico ?? l.descricao}
          </Text>
          <Text style={[fonte(), { color: c.apagado, fontSize: 12.5 }]} numberOfLines={1}>
            {sub}
          </Text>
        </View>
        <Text style={[fonte('600'), { color: estorno ? c.verde : c.texto, fontSize: 14 }]}>
          {estorno ? '+ ' : ''}
          {formatarReais(l.valor)}
        </Text>
        <Icone nome={p ? (aberto ? 'chevron-up' : 'chevron-down') : 'chevron-forward'} cor={c.apagado} tamanho={14} />
      </Pressable>

      {p && aberto ? (
        <View style={{ marginLeft: 44, gap: 4, paddingBottom: 4 }}>
          <Text style={[fonte(), { color: c.texto2, fontSize: 13 }]}>
            {p.total} × {formatarReais(p.valorDaParcela)} = {formatarReais(p.totalDaCompra)}
            {Number(p.restantes) > 0 ? ` · faltam ${p.restantes} (${formatarReais(p.valorRestante)})` : ' · esta é a última'}
          </Text>
          <Pressable
            accessibilityRole="button"
            onPress={() => router.push({ pathname: '/transacao/[id]', params: { id: l.transacaoId } })}
            hitSlop={6}
            style={{ alignSelf: 'flex-start', paddingVertical: 2 }}>
            <Text style={[fonte('600'), { color: c.link, fontSize: 13 }]}>Trocar categoria{cat ? ` (${cat.nome})` : ''}</Text>
          </Pressable>
          {p.lista.map((x) => {
            const agora = x.situacao === 'NestaFatura';
            return (
              <View key={x.numero} style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
                <Text style={[fonte(agora ? '700' : '400'), { width: 42, color: agora ? c.texto : c.apagado, fontSize: 13 }]}>
                  {x.numero}/{p.total}
                </Text>
                <Text style={[fonte(), { width: 46, color: c.apagado, fontSize: 13 }]}>{diaMes(x.data)}</Text>
                <Text style={[fonte(agora ? '600' : '400'), { flex: 1, color: agora ? c.texto : c.texto2, fontSize: 13 }]}>
                  {SITUACAO[x.situacao] ?? x.situacao}
                  {x.transacaoId ? '' : ' (data aproximada)'}
                </Text>
                <Text style={[fonte(agora ? '600' : '400'), { color: x.situacao === 'Paga' ? c.apagado : c.texto, fontSize: 13 }]}>
                  {formatarReais(x.valor)}
                </Text>
              </View>
            );
          })}
        </View>
      ) : null}
    </View>
  );
}

/** "2026-11-27" + (-1) → "2026-11-26". */
function somarDia(data: string, dias: number): string {
  const d = new Date(`${data}T12:00:00Z`);
  d.setUTCDate(d.getUTCDate() + dias);
  return d.toISOString().slice(0, 10);
}
