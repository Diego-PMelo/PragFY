/**
 * A evolução da conta mês a mês: as quatro séries (receitas, despesas, investimentos e dívidas), as torres do mês fechado
 * no Início e a curva da tela Evolução da conta. Gráficos feitos só com View, sem biblioteca nativa (chegam pelo EAS Update).
 */
import { router } from 'expo-router';
import { useRef, useState } from 'react';
import { Pressable, ScrollView, Text, View, type LayoutChangeEvent, type ScrollViewInstance } from 'react-native';

import type { MesDaEvolucao } from '@/api/client';
import { useEvolucao } from '@/api/consultas';
import { Icone } from '@/componentes/icone';
import { Cartao } from '@/componentes/ui';
import { useCores, type Paleta } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { nomeDoMes } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

export type Serie = 'receitas' | 'despesas' | 'investido' | 'dividas';

/** As séries, na ordem das torres (`curto` é o nome embaixo da torre). `subirEBom`: quando aumentar é bom (verde) ou ruim (vermelho). */
export const SERIES: { id: Serie; nome: string; curto: string; cor: string; subirEBom: boolean }[] = [
  { id: 'receitas', nome: 'Receitas', curto: 'Receitas', cor: '#1d9e63', subirEBom: true },
  { id: 'despesas', nome: 'Despesas', curto: 'Despesas', cor: '#f59e0b', subirEBom: false },
  { id: 'investido', nome: 'Investimentos', curto: 'Investido', cor: '#3355ff', subirEBom: true },
  { id: 'dividas', nome: 'Dívidas', curto: 'Dívidas', cor: '#e05252', subirEBom: false },
];

export const valorDa = (m: MesDaEvolucao | undefined, s: Serie) => (m ? Number(m[s]) : 0);

/** "+R$ 240,00", "−R$ 120,00" ou "igual". */
export function variacao(diferenca: number): string {
  if (Math.abs(diferenca) < 0.005) return 'igual';
  return `${diferenca > 0 ? '+' : '−'}${formatarReais(Math.abs(diferenca))}`;
}

/** Verde quando a mudança é boa, vermelho quando é ruim, apagado quando não mudou. */
export function corDaVariacao(c: Paleta, diferenca: number, subirEBom: boolean): string {
  if (Math.abs(diferenca) < 0.005) return c.apagado;
  return diferenca > 0 === subirEBom ? c.verde : c.vermelho;
}

/** "R$ 5,2 mil", "R$ 300": para os eixos, onde não cabe o valor inteiro. */
export function reaisCurto(valor: number): string {
  const abs = Math.abs(valor);
  const sinal = valor < 0 ? '−' : '';
  if (abs >= 1000) return `${sinal}R$ ${(abs / 1000).toLocaleString('pt-BR', { maximumFractionDigits: abs >= 10000 ? 0 : 1 })} mil`;
  return `${sinal}R$ ${Math.round(abs)}`;
}

/**
 * Torres lado a lado, uma por série; o tracinho em cada torre marca onde ela estava no mês anterior.
 * Investido negativo (resgatou mais do que guardou) fica sem torre.
 */
export function Torres({ atual, anterior, altura = 120 }: { atual: MesDaEvolucao; anterior?: MesDaEvolucao; altura?: number }) {
  const c = useCores();
  const maximo = Math.max(1, ...SERIES.flatMap((s) => [valorDa(atual, s.id), valorDa(anterior, s.id)]));
  return (
    <View style={{ gap: 6 }}>
      <View style={{ flexDirection: 'row', alignItems: 'flex-end', gap: 14, height: altura, paddingHorizontal: 6, borderBottomWidth: 1, borderBottomColor: c.borda }}>
        {SERIES.map((s) => {
          const v = Math.max(0, valorDa(atual, s.id));
          const antes = anterior ? Math.max(0, valorDa(anterior, s.id)) : null;
          return (
            <View key={s.id} style={{ flex: 1, height: '100%', justifyContent: 'flex-end' }}>
              <View
                style={{
                  height: `${Math.max(v > 0 ? 3 : 0, (v / maximo) * 100)}%`,
                  backgroundColor: s.cor,
                  borderTopLeftRadius: 8,
                  borderTopRightRadius: 8,
                }}
              />
              {antes !== null && antes > 0 ? (
                <View
                  accessibilityElementsHidden
                  style={{ position: 'absolute', left: -3, right: -3, bottom: `${(antes / maximo) * 100}%`, height: 2, borderRadius: 1, backgroundColor: c.texto2, opacity: 0.7 }}
                />
              ) : null}
            </View>
          );
        })}
      </View>
      <View style={{ flexDirection: 'row', gap: 14, paddingHorizontal: 6 }}>
        {SERIES.map((s) => (
          <Text key={s.id} style={[fonte('500'), { flex: 1, textAlign: 'center', color: c.apagado, fontSize: 11 }]} numberOfLines={1}>
            {s.curto}
          </Text>
        ))}
      </View>
    </View>
  );
}

/** A legenda das torres: cor, nome, valor do mês e quanto mudou do mês anterior. */
export function LegendaDoMes({ atual, anterior }: { atual: MesDaEvolucao; anterior?: MesDaEvolucao }) {
  const c = useCores();
  return (
    <View style={{ gap: 2 }}>
      {SERIES.map((s) => {
        const v = valorDa(atual, s.id);
        const diferenca = v - valorDa(anterior, s.id);
        return (
          <View key={s.id} style={{ flexDirection: 'row', alignItems: 'center', gap: 10, paddingVertical: 5 }}>
            <View style={{ width: 10, height: 10, borderRadius: 3, backgroundColor: s.cor }} />
            <Text style={[fonte('500'), { flex: 1, color: c.texto, fontSize: 14 }]}>
              {s.id === 'investido' && v < 0 ? 'Resgatou' : s.nome}
            </Text>
            <Text style={[fonte('700'), { color: c.texto, fontSize: 14 }]}>{formatarReais(Math.abs(v))}</Text>
            {anterior ? (
              <Text style={[fonte('600'), { color: corDaVariacao(c, diferenca, s.subirEBom), fontSize: 12.5, minWidth: 92, textAlign: 'right' }]}>
                {variacao(diferenca)}
              </Text>
            ) : null}
          </View>
        );
      })}
    </View>
  );
}

/** O card do Início: o último mês fechado em torres, comparado com o anterior. Toca para abrir a Evolução da conta. */
export function CartaoMesFechado() {
  const c = useCores();
  const evolucao = useEvolucao();
  const meses = evolucao.data ?? [];
  const atual = meses.at(-1);
  if (!atual) return null;
  const anterior = meses.at(-2);
  const [nome] = nomeDoMes(atual.mes).split(' de ');
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={`${nome}, mês fechado. Ver a evolução da conta`}
      onPress={() => router.push('/evolucao')}
      style={({ pressed }) => (pressed ? { opacity: 0.85 } : null)}>
      <Cartao>
        <View style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
          <View style={{ flex: 1 }}>
            <Text style={[fonte('600'), { color: c.apagado, fontSize: 12, letterSpacing: 0.6, textTransform: 'uppercase' }]}>Mês fechado</Text>
            <Text style={[fonte('700'), { color: c.texto, fontSize: 17 }]}>{nome}</Text>
          </View>
          {anterior ? <Text style={[fonte(), { color: c.apagado, fontSize: 12.5 }]}>vs. {nomeDoMes(anterior.mes).split(' de ')[0].toLowerCase()}</Text> : null}
          <Icone nome="chevron-forward" cor={c.apagado} tamanho={18} />
        </View>
        <Torres atual={atual} anterior={anterior} />
        <LegendaDoMes atual={atual} anterior={anterior} />
        <View style={{ flexDirection: 'row', alignItems: 'center', gap: 6, paddingTop: 10, borderTopWidth: 1, borderTopColor: c.borda }}>
          <Icone nome="analytics-outline" cor={c.link} tamanho={16} />
          <Text style={[fonte('600'), { flex: 1, color: c.link, fontSize: 14 }]}>Ver a evolução da conta</Text>
        </View>
      </Cartao>
    </Pressable>
  );
}

/** Largura de cada mês na curva: com mais meses do que cabe na tela, a curva rola para o lado. */
const LARGURA_POR_MES = 40;

/**
 * O eixo de valores: começa no zero (ou abaixo, se algum valor for negativo) e vai até um número redondo
 * com uma folga em cima, em passos de 1, 2, 2,5 ou 5 (x 10^n). Assim a linha mais alta não cola no topo,
 * subidas e quedas ficam na proporção real, e as marcas do eixo são fáceis de ler (R$ 2 mil, R$ 4 mil...).
 */
export function escalaDoEixo(minimo: number, maximo: number, faixas = 4): number[] {
  const topo = Math.max(0, maximo) * 1.1;
  const base = Math.min(0, minimo) * 1.1;
  const bruto = Math.max(1, topo - base) / faixas;
  const potencia = 10 ** Math.floor(Math.log10(bruto));
  const passo = [1, 2, 2.5, 5, 10].map((m) => m * potencia).find((p) => p >= bruto) ?? 10 * potencia;
  const de = Math.floor(base / passo) * passo;
  const ate = Math.max(passo, Math.ceil(topo / passo) * passo);
  const marcas: number[] = [];
  for (let v = de; v <= ate + passo / 2; v += passo) marcas.push(Math.round(v * 100) / 100);
  return marcas;
}

/**
 * A curva de cada série, mês a mês, com o eixo de valores fixo à esquerda. Com muitos meses, a curva rola para o lado
 * e abre no mês mais recente. Toca num mês para ver os valores dele embaixo. As linhas são Views giradas entre um ponto e outro.
 */
export function GraficoDeLinhas({
  meses,
  series,
  selecionado,
  onSelecionar,
  altura = 170,
}: {
  meses: MesDaEvolucao[];
  series: Serie[];
  selecionado: number;
  onSelecionar: (i: number) => void;
  altura?: number;
}) {
  const c = useCores();
  const rolagem = useRef<ScrollViewInstance>(null);
  const [visivel, setVisivel] = useState(0);
  const visiveis = SERIES.filter((s) => series.includes(s.id));
  const valores = meses.flatMap((m) => visiveis.map((s) => valorDa(m, s.id)));
  const marcas = escalaDoEixo(Math.min(0, ...valores), Math.max(0, ...valores));
  const de = marcas[0];
  const ate = marcas[marcas.length - 1];
  const n = meses.length;
  const largura = Math.max(visivel, n * LARGURA_POR_MES);
  const rola = visivel > 0 && largura > visivel;
  // Margem dos lados, para o primeiro e o último ponto (e o nome do mês) não colarem na borda
  const margem = 20;
  const x = (i: number) => (n === 1 ? largura / 2 : margem + (i * (largura - 2 * margem)) / (n - 1));
  const y = (v: number) => altura - ((v - de) / (ate - de)) * altura;

  return (
    <View style={{ gap: 6, marginTop: 6 }}>
      <View style={{ flexDirection: 'row', gap: 6 }}>
        <View style={{ width: 56, height: altura }}>
          {marcas.map((v) => (
            <Text key={v} style={[fonte(), { position: 'absolute', right: 0, top: y(v) - 7, color: c.apagado, fontSize: 10.5 }]}>
              {reaisCurto(v)}
            </Text>
          ))}
        </View>
        <View style={{ flex: 1 }} onLayout={(e: LayoutChangeEvent) => setVisivel(e.nativeEvent.layout.width)}>
          {visivel > 0 ? (
            <ScrollView
              ref={rolagem}
              horizontal
              scrollEnabled={rola}
              showsHorizontalScrollIndicator={false}
              onContentSizeChange={() => rolagem.current?.scrollToEnd({ animated: false })}>
              <View style={{ width: largura }}>
                <View style={{ height: altura }}>
                  {marcas.map((v) => (
                    <View key={v} style={{ position: 'absolute', left: 0, right: 0, top: y(v), height: 1, backgroundColor: c.borda, opacity: v === 0 ? 1 : 0.6 }} />
                  ))}
                  <View style={{ position: 'absolute', top: 0, bottom: 0, left: x(selecionado) - 0.5, width: 1, backgroundColor: c.texto2, opacity: 0.35 }} />
                  {visiveis.map((s) =>
                    meses.slice(1).map((m, j) => {
                      const x1 = x(j);
                      const y1 = y(valorDa(meses[j], s.id));
                      const x2 = x(j + 1);
                      const y2 = y(valorDa(m, s.id));
                      const comprimento = Math.hypot(x2 - x1, y2 - y1);
                      const angulo = (Math.atan2(y2 - y1, x2 - x1) * 180) / Math.PI;
                      return (
                        <View
                          key={`${s.id}-${j}`}
                          style={{
                            position: 'absolute',
                            left: (x1 + x2) / 2 - comprimento / 2,
                            top: (y1 + y2) / 2 - 1.25,
                            width: comprimento,
                            height: 2.5,
                            borderRadius: 1.25,
                            backgroundColor: s.cor,
                            transform: [{ rotate: `${angulo}deg` }],
                          }}
                        />
                      );
                    }),
                  )}
                  {visiveis.map((s) =>
                    meses.map((m, i) => {
                      const grande = i === selecionado;
                      const r = grande ? 5 : 3;
                      return (
                        <View
                          key={`${s.id}-p${i}`}
                          style={{
                            position: 'absolute',
                            left: x(i) - r,
                            top: y(valorDa(m, s.id)) - r,
                            width: r * 2,
                            height: r * 2,
                            borderRadius: r,
                            backgroundColor: grande ? s.cor : c.cartao,
                            borderWidth: grande ? 0 : 2,
                            borderColor: s.cor,
                          }}
                        />
                      );
                    }),
                  )}
                  {/* Áreas de toque, uma por mês, centradas no ponto */}
                  {meses.map((m, i) => (
                    <Pressable
                      key={m.mes}
                      accessibilityRole="button"
                      accessibilityLabel={nomeDoMes(m.mes)}
                      onPress={() => onSelecionar(i)}
                      style={{ position: 'absolute', top: 0, bottom: 0, left: x(i) - LARGURA_POR_MES / 2, width: LARGURA_POR_MES }}
                    />
                  ))}
                </View>
                <View style={{ height: 18, marginTop: 6 }}>
                  {meses.map((m, i) => (
                    <Text
                      key={m.mes}
                      style={[
                        fonte(i === selecionado ? '700' : '400'),
                        { position: 'absolute', left: x(i) - 22, width: 44, textAlign: 'center', fontSize: 11, color: i === selecionado ? c.texto : c.apagado },
                      ]}>
                      {rotuloDoMes(m.mes, i === 0 || m.mes.endsWith('-01'))}
                    </Text>
                  ))}
                </View>
              </View>
            </ScrollView>
          ) : null}
        </View>
      </View>
      {rola ? <Text style={[fonte(), { color: c.apagado, fontSize: 11.5, textAlign: 'right' }]}>Arraste para o lado para ver os meses anteriores</Text> : null}
    </View>
  );
}

/** "nov" ou, no primeiro mês e em janeiro (quando o ano vira), "jan/26". */
export function rotuloDoMes(mes: string, comAno = false): string {
  const [nome, ano] = nomeDoMes(mes).split(' de ');
  return `${nome.slice(0, 3).toLowerCase()}${comAno ? `/${ano.slice(2)}` : ''}`;
}
