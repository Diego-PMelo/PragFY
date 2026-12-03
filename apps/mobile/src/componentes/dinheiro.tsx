/**
 * O dinheiro do mês, o saldo e as dívidas. As mesmas peças no Início, no Extrato e no Plano,
 * com as mesmas cores e palavras (DESTINOS em tema/cores.ts):
 * Entrou; Saiu (contas da vida, serviços, transações, outros, dívidas); Investido (caixinha e investimentos, que não é gasto).
 */
import { router } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Pressable, Text, View } from 'react-native';

import type { Extrato, TotalPorDestino } from '@/api/client';
import { useCategorias, usePatrimonio } from '@/api/consultas';
import { useSincronizando } from '@/api/sincronizacao';
import { Icone, type NomeIcone } from '@/componentes/icone';
import { Cartao } from '@/componentes/ui';
import { DESTINOS, useCores, type IdDestino } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { mesAtual, nomeDoMes, porcento, somarMeses } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

const DE_GASTO: IdDestino[] = ['ContasDaVida', 'Servicos', 'Transacoes', 'Outros', 'Dividas'];

const PIX_E_TED = new Set(['pix-saida', 'ted-saida', 'pix-entrada', 'ted-entrada']);

/** "46%", sem casas; vazio quando não faz sentido (nada entrou, valor negativo, ou mais do que entrou). */
function pct(valor: number, entrou: number): string {
  if (entrou <= 0 || valor <= 0 || valor > entrou) return '';
  const p = (valor / entrou) * 100;
  return p < 1 ? '<1%' : `${Math.round(p)}%`;
}

const total = (destinos: TotalPorDestino[], id: IdDestino) => Number(destinos.find((d) => d.destino === id)?.total ?? 0);

/** Barra empilhada sobre o que entrou: cada parte com a sua largura, e o resto do trilho vazio. */
export function Barra({ partes, entrou, altura = 14 }: { partes: { cor: string; valor: number }[]; entrou: number; altura?: number }) {
  const c = useCores();
  const visiveis = partes.filter((p) => p.valor > 0);
  const resto = Math.max(0, entrou - visiveis.reduce((s, p) => s + p.valor, 0));
  return (
    <View style={{ flexDirection: 'row', height: altura, borderRadius: altura / 2, overflow: 'hidden', backgroundColor: c.input, gap: 2 }}>
      {visiveis.map((p, i) => (
        <View key={i} style={{ flex: p.valor, backgroundColor: p.cor }} />
      ))}
      {resto > 0 ? <View style={{ flex: resto }} /> : null}
    </View>
  );
}

/** As partes da barra do mês: os três destinos de gasto e o investido. */
function partesDoMes(destinos: TotalPorDestino[]) {
  return [...DE_GASTO, 'Investido' as IdDestino].map((id) => ({ cor: DESTINOS[id].cor, valor: total(destinos, id) }));
}

/** Uma linha: rótulo, valor e %; com `filhos`, toca para abrir. */
function Linha({
  rotulo,
  valor,
  percentual,
  cor,
  corValor,
  forte,
  recuo,
  aberto,
  onPress,
}: {
  rotulo: string;
  valor: string;
  percentual?: string;
  cor?: string;
  corValor?: string;
  forte?: boolean;
  recuo?: boolean;
  aberto?: boolean;
  onPress?: () => void;
}) {
  const c = useCores();
  return (
    <Pressable
      accessibilityRole={onPress ? 'button' : undefined}
      accessibilityState={onPress ? { expanded: !!aberto } : undefined}
      disabled={!onPress}
      onPress={onPress}
      style={({ pressed }) => [{ flexDirection: 'row', alignItems: 'center', gap: 10, paddingVertical: recuo ? 4 : 7 }, pressed ? { opacity: 0.7 } : null]}>
      {cor ? <View style={{ width: 10, height: 10, borderRadius: 5, backgroundColor: cor }} /> : <View style={{ width: 10 }} />}
      <Text style={[fonte(forte ? '600' : recuo ? '400' : '500'), { flex: 1, color: recuo ? c.texto2 : c.texto, fontSize: recuo ? 13.5 : 14.5 }]} numberOfLines={recuo ? 2 : 1}>
        {rotulo}
      </Text>
      <Text style={[fonte(forte ? '800' : recuo ? '600' : '700'), { color: corValor ?? c.texto, fontSize: recuo ? 13.5 : forte ? 16 : 14.5 }]}>{valor}</Text>
      <Text style={[fonte('500'), { color: c.apagado, fontSize: 13, width: 40, textAlign: 'right' }]}>{percentual ?? ''}</Text>
      <View style={{ width: 14 }}>{onPress ? <Icone nome={aberto ? 'chevron-up' : 'chevron-down'} cor={c.apagado} tamanho={14} /> : null}</View>
    </Pressable>
  );
}

type ItemDoDetalhe = { chave: string; rotulo: string; valor: number; pendente?: boolean };

/** O que abre embaixo de uma linha: os itens, com o % do que entrou, e o atalho para o extrato já filtrado. */
function Detalhe({ cor, itens, entrou, filtro, mes }: { cor: string; itens: ItemDoDetalhe[]; entrou: number; filtro?: string; mes?: string }) {
  const c = useCores();
  return (
    <View style={{ marginLeft: 4, marginBottom: 6, paddingLeft: 6, borderLeftWidth: 2, borderLeftColor: cor }}>
      {itens.map((i) => (
        <Linha key={i.chave} recuo rotulo={i.rotulo} corValor={i.pendente ? c.ambar : undefined} valor={formatarReais(i.valor)} percentual={pct(i.valor, entrou)} />
      ))}
      {mes && filtro ? (
        <Pressable accessibilityRole="link" onPress={() => router.push({ pathname: '/gastos', params: { destino: filtro, mes } })} hitSlop={6} style={{ paddingLeft: 20, paddingTop: 4 }}>
          <Text style={[fonte('600'), { color: c.link, fontSize: 13 }]}>Ver no extrato</Text>
        </Pressable>
      ) : null}
    </View>
  );
}

/** Nome de uma categoria, ou "A classificar" quando ainda não tem. */
function useNomeDaCategoria() {
  const { indice } = useCategorias();
  return (id: string | null | undefined) => (id ? indice.get(id)?.nome : null) ?? 'A classificar';
}

/** Um destino de gasto, que abre nas categorias. */
function Destino({ d, entrou, mes }: { d: TotalPorDestino; entrou: number; mes?: string }) {
  const nome = useNomeDaCategoria();
  const [aberto, setAberto] = useState(false);
  const id = d.destino as IdDestino;
  const valor = Number(d.total);
  return (
    <View>
      <Linha
        rotulo={DESTINOS[id].nome}
        valor={formatarReais(valor)}
        percentual={pct(valor, entrou)}
        cor={DESTINOS[id].cor}
        aberto={aberto}
        onPress={d.categorias.length > 0 ? () => setAberto(!aberto) : undefined}
      />
      {aberto ? (
        <Detalhe
          cor={DESTINOS[id].cor}
          entrou={entrou}
          filtro={id}
          mes={mes}
          itens={d.categorias.map((cat) => ({
            chave: cat.categoriaId || 'sem',
            // Em Transações, fora o Pix e a TED, são as compras no débito
            rotulo:
              id === 'Transacoes' && !PIX_E_TED.has(cat.categoriaId ?? '')
                ? `Débito · ${nome(cat.categoriaId)}`
                : cat.categoriaId === 'fatura-cartao'
                  ? 'Fatura do cartão'
                  : nome(cat.categoriaId),
            valor: Number(cat.total),
            pendente: !cat.categoriaId,
          }))}
        />
      ) : null}
    </View>
  );
}

/** O que entrou no mês, inclusive o dinheiro de empréstimo (o saldo dele aparece em Dívidas). */
export const entrouNoMes = (e: Extrato) => Number(e.entradas);

/**
 * O mês como numa planilha: quanto entrou, quanto saiu e quanto foi investido. Cada linha abre no detalhe:
 * de onde veio o que entrou, os destinos do que saiu (e as categorias deles) e o que foi e voltou da caixinha.
 * "Saiu" é só o que saiu de fato da conta para gastos; o que foi para a caixinha fica em "Investido".
 * Compacto (Extrato): barra mais fina.
 */
export function ResumoDoMes({ extrato: e, mes, compacto }: { extrato: Extrato; mes?: string; compacto?: boolean }) {
  const c = useCores();
  const nome = useNomeDaCategoria();
  const [aberta, setAberta] = useState<'entrou' | 'saiu' | 'investido' | null>(null);
  const alternar = (l: 'entrou' | 'saiu' | 'investido') => setAberta(aberta === l ? null : l);
  const entrou = entrouNoMes(e);
  const gastos = e.destinos.filter((d) => DE_GASTO.includes(d.destino as IdDestino));
  const saiu = gastos.reduce((s, d) => s + Number(d.total), 0);
  const investido = total(e.destinos, 'Investido');

  const deOndeVeio: ItemDoDetalhe[] = e.entradasPorCategoria.map((cat) => ({
    chave: cat.categoriaId || 'sem',
    rotulo: nome(cat.categoriaId),
    valor: Number(cat.total),
    pendente: !cat.categoriaId,
  }));
  const caixinha: ItemDoDetalhe[] = [
    ...(Number(e.aplicado) > 0 ? [{ chave: 'foi', rotulo: 'Aplicou', valor: Number(e.aplicado) }] : []),
    ...(Number(e.resgatado) > 0 ? [{ chave: 'voltou', rotulo: 'Resgatou', valor: Number(e.resgatado) }] : []),
  ];

  return (
    <View style={{ gap: 6 }}>
      <Barra partes={partesDoMes(e.destinos)} entrou={entrou} altura={compacto ? 10 : 14} />
      <View>
        <Linha
          rotulo="Entrou"
          valor={formatarReais(entrou)}
          corValor={c.verde}
          forte
          aberto={aberta === 'entrou'}
          onPress={deOndeVeio.length > 0 ? () => alternar('entrou') : undefined}
        />
        {aberta === 'entrou' ? <Detalhe cor={c.verde} itens={deOndeVeio} entrou={entrou} filtro="entradas" mes={mes} /> : null}
        <Linha
          rotulo="Saiu"
          valor={formatarReais(saiu)}
          percentual={pct(saiu, entrou)}
          forte
          aberto={aberta === 'saiu'}
          onPress={() => alternar('saiu')}
        />
        {aberta === 'saiu' ? (
          <View style={{ marginLeft: 10 }}>
            {gastos.map((d) => (
              <Destino key={d.destino} d={d} entrou={entrou} mes={mes} />
            ))}
          </View>
        ) : null}
        <Linha
          rotulo={investido < 0 ? 'Resgatou do investido' : 'Investido'}
          valor={formatarReais(Math.abs(investido))}
          percentual={pct(investido, entrou)}
          cor={DESTINOS.Investido.cor}
          corValor={DESTINOS.Investido.cor}
          forte
          aberto={aberta === 'investido'}
          onPress={caixinha.length > 0 ? () => alternar('investido') : undefined}
        />
        {aberta === 'investido' ? <Detalhe cor={DESTINOS.Investido.cor} itens={caixinha} entrou={entrou} filtro="Investido" mes={mes} /> : null}
      </View>
    </View>
  );
}

/**
 * O mês normal do plano: o que entra, o que sai em cada destino e o que sobra (o que dá para investir).
 * Mesmas cores e barra do mês real, para comparar.
 */
export function MesNormal({ destinos, renda }: { destinos: TotalPorDestino[]; renda: number }) {
  const c = useCores();
  const sobra = total(destinos, 'FicouNaConta');
  const gastos = destinos.filter((d) => DE_GASTO.includes(d.destino as IdDestino));
  return (
    <View style={{ gap: 6 }}>
      <Barra partes={gastos.map((d) => ({ cor: DESTINOS[d.destino as IdDestino].cor, valor: Number(d.total) }))} entrou={renda} />
      <View>
        <Linha rotulo="Entra" valor={formatarReais(renda)} corValor={c.verde} forte />
        {gastos.map((d) => (
          <Destino key={d.destino} d={d} entrou={renda} />
        ))}
        <Linha
          rotulo={sobra < 0 ? 'Falta' : 'Sobra'}
          valor={formatarReais(Math.abs(sobra))}
          percentual={pct(sobra, renda)}
          corValor={sobra < 0 ? c.vermelho : c.verde}
          forte
        />
      </View>
    </View>
  );
}

/** A primeira coisa do Início: quanto tem na conta agora (e, menor, quanto está investido). */
export function SaldoNaConta() {
  const c = useCores();
  const p = usePatrimonio().data;
  const sincronizando = useSincronizando((s) => s.ativo);
  if (!p) return null;
  const investido = Number(p.guardado) + Number(p.investido);
  return (
    <Cartao>
      <View style={{ flexDirection: 'row', alignItems: 'center', gap: 6 }}>
        <Icone nome="wallet-outline" cor={c.apagado} tamanho={15} />
        <Text style={[fonte('500'), { flex: 1, color: c.apagado, fontSize: 13.5 }]}>Saldo na conta</Text>
        {sincronizando ? (
          <>
            <ActivityIndicator size="small" color={c.apagado} />
            <Text style={[fonte(), { color: c.apagado, fontSize: 12 }]}>Atualizando com o banco…</Text>
          </>
        ) : null}
      </View>
      <Text style={[fonte('800'), { color: Number(p.naConta) < 0 ? c.vermelho : c.texto, fontSize: 32, letterSpacing: -0.6 }]} numberOfLines={1} adjustsFontSizeToFit>
        {formatarReais(p.naConta)}
      </Text>
      {investido > 0 ? (
        <Text style={[fonte(), { color: c.texto2, fontSize: 13 }]}>
          E mais <Text style={[fonte('700'), { color: DESTINOS.Investido.cor }]}>{formatarReais(investido)}</Text> investidos
        </Text>
      ) : null}
    </Cartao>
  );
}

export const NOME_DO_TIPO: Record<string, string> = {
  Emprestimo: 'Empréstimo',
  Financiamento: 'Financiamento',
  ChequeEspecial: 'Cheque especial',
  CartaoRotativo: 'Rotativo do cartão',
  Outra: 'Dívida',
};

/** As dívidas de agora, uma a uma: empréstimos e financiamentos, e o limite usado do cartão (fatura e parcelas futuras). */
export function Dividas() {
  const c = useCores();
  const p = usePatrimonio().data;
  if (!p) return null;
  const itens: { chave: string; rotulo: string; sub?: string; valor: number; abrir: () => void }[] = [
    ...p.dividas.map((d) => ({
      chave: d.id,
      abrir: () => router.push({ pathname: '/divida/[id]', params: { id: d.id } }),
      rotulo: d.nome || NOME_DO_TIPO[d.tipo] || 'Dívida',
      sub: [
        d.parcelasRestantes && d.parcelaMensal ? `${d.parcelasRestantes} ${d.parcelasRestantes === 1 ? 'parcela' : 'parcelas'} de ${formatarReais(d.parcelaMensal)}` : null,
        d.taxaMensal ? `${porcento(d.taxaMensal)} ao mês` : null,
      ].filter(Boolean).join(' · ') || undefined,
      valor: Number(d.saldo),
    })),
    ...(Number(p.limiteUsado) > 0
      ? [{
          chave: 'cartao',
          abrir: () => router.push('/fatura'),
          rotulo: 'Limite usado do cartão',
          sub: Number(p.parcelasFuturas) > 0 ? `Fatura atual ${formatarReais(p.faturaAtual)} + ${formatarReais(p.parcelasFuturas)} em parcelas futuras` : 'É a fatura atual',
          valor: Number(p.limiteUsado),
        }]
      : []),
  ];
  return (
    <Cartao>
      <View style={{ flexDirection: 'row', alignItems: 'center' }}>
        <Text style={[fonte('700'), { flex: 1, color: c.texto, fontSize: 15 }]}>Dívidas</Text>
        {itens.length > 0 ? <Text style={[fonte('800'), { color: c.vermelho, fontSize: 16 }]}>{formatarReais(p.deve)}</Text> : null}
      </View>
      {itens.length === 0 ? <Text style={[fonte(), { color: c.texto2, fontSize: 13.5 }]}>Nenhuma dívida nos bancos conectados.</Text> : null}
      {itens.map((i) => (
        <Pressable
          key={i.chave}
          accessibilityRole="button"
          accessibilityLabel={`${i.rotulo}, ${formatarReais(i.valor)}. Ver detalhes`}
          onPress={i.abrir}
          style={({ pressed }) => ({ flexDirection: 'row', alignItems: 'center', gap: 10, paddingTop: 4, opacity: pressed ? 0.6 : 1 })}>
          <View style={{ flex: 1, minWidth: 0, gap: 1 }}>
            <Text style={[fonte('500'), { color: c.texto, fontSize: 14.5 }]} numberOfLines={1}>
              {i.rotulo}
            </Text>
            {i.sub ? <Text style={[fonte(), { color: c.apagado, fontSize: 12.5 }]}>{i.sub}</Text> : null}
          </View>
          <Text style={[fonte('700'), { color: c.texto, fontSize: 14.5 }]}>{formatarReais(i.valor)}</Text>
          <Icone nome="chevron-forward" cor={c.apagado} tamanho={16} />
        </Pressable>
      ))}
    </Cartao>
  );
}

/** Troca o mês: setas dos dois lados do nome. Sem `ate`, vai para qualquer mês; com `ate`, não passa dele. */
export function SeletorDeMes({ mes, onChange, ate, comAno }: { mes: string; onChange: (m: string) => void; ate?: string; comAno?: boolean }) {
  const c = useCores();
  const podeAvancar = !ate || mes < ate;
  const [nome, ano] = nomeDoMes(mes).split(' de ');
  const seta = (icone: NomeIcone, rotulo: string, onPress?: () => void) => (
    <Pressable accessibilityRole="button" accessibilityLabel={rotulo} disabled={!onPress} onPress={onPress} hitSlop={6} style={{ padding: 8, opacity: onPress ? 1 : 0.3 }}>
      <Icone nome={icone} cor={c.texto2} tamanho={18} />
    </Pressable>
  );
  return (
    <View style={{ flexDirection: 'row', alignItems: 'center' }}>
      {seta('chevron-back', 'Mês anterior', () => onChange(somarMeses(mes, -1)))}
      <Text style={[fonte('700'), { flex: 1, textAlign: 'center', color: c.texto, fontSize: 16 }]}>
        {nome}
        {comAno || ano !== mesAtual().slice(0, 4) ? ` ${ano}` : ''}
      </Text>
      {seta('chevron-forward', 'Próximo mês', podeAvancar ? () => onChange(somarMeses(mes, 1)) : undefined)}
    </View>
  );
}
