import { router } from 'expo-router';
import { useState } from 'react';
import { Pressable, Text, View } from 'react-native';

import type { Extrato, Transacao } from '@/api/client';
import { useCategorias, useExtrato } from '@/api/consultas';
import { AvisoPendente, Cabecalho, Saldos, Secao } from '@/componentes/blocos';
import { Icone, corSuave, iconeDaCategoria } from '@/componentes/icone';
import { Aviso, Carregando, Cartao, Chips, Tela, Texto } from '@/componentes/ui';
import { RAIO, useCores, type Paleta } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { diaMes, diaPorExtenso, mesAtual, nomeDoMes, somarMeses } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

type Filtro = 'todas' | 'entradas' | 'saidas';

export default function Gastos() {
  const cores = useCores();
  const [mes, setMes] = useState(mesAtual());
  const [filtro, setFiltro] = useState<Filtro>('todas');
  const extrato = useExtrato(mes);
  const { indice, transferencias } = useCategorias();

  const e = extrato.data;
  const resultado = Number(e?.resultado ?? 0);
  const saidas = Number(e?.saidas ?? 0);
  const guardado = Number(e?.guardado ?? 0);

  // Entradas e Saídas mostram o que conta no Entrou/Saiu; caixinha, fatura e entre contas só aparecem em Todas
  const transacoes = (e?.transacoes ?? []).filter(
    (t) =>
      filtro === 'todas' ||
      (!transferencias.has(t.categoriaId ?? '') && (filtro === 'entradas' ? t.direcao === 'Entrada' : t.direcao !== 'Entrada')),
  );
  // Parcelas do cartão com data futura: o banco já lista, mas só contam quando chegar o dia
  const previstas = transacoes.filter((t) => t.prevista).reverse();
  // Agrupa por dia, na ordem em que a API manda (mais recentes primeiro)
  const porDia = new Map<string, Transacao[]>();
  transacoes
    .filter((t) => !t.prevista)
    .forEach((t) => porDia.set(t.data.slice(0, 10), [...(porDia.get(t.data.slice(0, 10)) ?? []), t]));

  return (
    <Tela>
      <Cabecalho
        titulo="Gastos"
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

      {mes === mesAtual() ? <Saldos /> : null}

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

          <View style={{ flexDirection: 'row', gap: 8 }}>
            <Total rotulo="Entrou" valor={formatarReais(e.entradas)} cor={cores.verde} />
            <Total rotulo="Saiu" valor={formatarReais(e.saidas)} cor={cores.vermelho} />
            <Total rotulo="Resultado" valor={`${resultado < 0 ? '−' : ''}${formatarReais(Math.abs(resultado))}`} cor={resultado < 0 ? cores.vermelho : cores.verde} />
          </View>
          {guardado !== 0 ? (
            <View style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
              <Icone nome="lock-closed-outline" cor={cores.link} tamanho={15} />
              <Text style={[fonte('500'), { flex: 1, color: cores.texto, fontSize: 13.5 }]}>
                {guardado > 0 ? 'Guardou na caixinha' : 'Resgatou da caixinha'}{' '}
                <Text style={[fonte('700'), { color: cores.link }]}>{formatarReais(Math.abs(guardado))}</Text> neste mês
              </Text>
            </View>
          ) : null}
          <Texto fraco>
            Caixinha e investimentos, pagamento da fatura e transferências entre suas contas não entram nessa conta: o dinheiro continua seu. O
            dinheiro de um empréstimo também não: conta cada parcela paga, no mês em que sai.
          </Texto>

          {e.fixos && (e.fixos.jaPagos.length > 0 || e.fixos.aindaVem.length > 0) ? <FixosDoMes fixos={e.fixos} /> : null}

          {e.saidasPorCategoria.length > 0 ? (
            <>
              <Secao titulo="Para onde foi" />
              <Cartao>
                {e.saidasPorCategoria.map((c) => {
                  const cat = indice.get(c.categoriaId);
                  const fracao = saidas > 0 ? Number(c.total) / saidas : 0;
                  return (
                    <View key={c.categoriaId} style={{ gap: 6, paddingVertical: 4 }}>
                      <View style={{ flexDirection: 'row', alignItems: 'center', gap: 10 }}>
                        <Icone nome={iconeDaCategoria(cat?.icone)} cor={cat?.cor ?? cores.apagado} tamanho={16} />
                        <Text style={[fonte('500'), { flex: 1, color: cores.texto, fontSize: 14 }]} numberOfLines={1}>
                          {cat?.nome ?? c.categoriaId}
                        </Text>
                        <Text style={[fonte('600'), { color: cores.texto, fontSize: 14 }]}>{formatarReais(c.total)}</Text>
                      </View>
                      <View style={{ height: 4, borderRadius: 2, backgroundColor: cores.input, overflow: 'hidden' }}>
                        <View style={{ height: 4, borderRadius: 2, width: `${Math.max(2, fracao * 100)}%`, backgroundColor: cat?.cor ?? cores.destaque }} />
                      </View>
                    </View>
                  );
                })}
              </Cartao>
            </>
          ) : null}

          <View style={{ marginTop: 6 }}>
            <Chips
              opcoes={[
                { id: 'todas', rotulo: 'Todas' },
                { id: 'entradas', rotulo: 'Entradas' },
                { id: 'saidas', rotulo: 'Saídas' },
              ]}
              valor={filtro}
              onChange={(v) => setFiltro(v as Filtro)}
            />
          </View>

          {transacoes.length === 0 ? <Texto fraco>Nenhuma transação neste mês.</Texto> : null}

          {previstas.length > 0 ? (
            <View style={{ gap: 8 }}>
              <Text style={[fonte('600'), { color: cores.apagado, fontSize: 12, letterSpacing: 0.8, textTransform: 'uppercase', marginTop: 6 }]}>
                Próximas parcelas · {formatarReais(e.saidasPrevistas)}
              </Text>
              <Texto fraco>Ainda não entram no Saiu. Contam no dia em que caírem.</Texto>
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

function Total({ rotulo, valor, cor }: { rotulo: string; valor: string; cor: string }) {
  const c = useCores();
  return (
    <View style={{ flex: 1, backgroundColor: c.cartao, borderColor: c.borda, borderWidth: 1, borderRadius: 14, paddingVertical: 10, paddingHorizontal: 8, gap: 2 }}>
      <Text style={[fonte(), { color: c.apagado, fontSize: 12 }]}>{rotulo}</Text>
      <Text style={[fonte('700'), { color: cor, fontSize: 13, letterSpacing: -0.3 }]} numberOfLines={1} adjustsFontSizeToFit>
        {valor}
      </Text>
    </View>
  );
}

/** Os gastos fixos do mês: quanto se espera, o que já saiu e o que ainda vem (com o dia em que costuma cair). */
function FixosDoMes({ fixos }: { fixos: NonNullable<Extrato['fixos']> }) {
  const c = useCores();
  const { indice } = useCategorias();
  return (
    <>
      <Secao titulo={`Fixos do mês · ${formatarReais(fixos.esperado)}`} />
      <Cartao>
        <Texto fraco>
          {fixos.jaPagos.length > 0
            ? `${fixos.jaPagos.length} já ${fixos.jaPagos.length === 1 ? 'saiu' : 'saíram'} (${formatarReais(fixos.jaPago)}).`
            : 'Nenhum saiu ainda.'}{' '}
          {fixos.aindaVem.length > 0 ? 'Ainda vêm:' : 'Todos já saíram.'}
        </Texto>
        {fixos.aindaVem.map((f) => {
          const cat = f.categoriaId ? indice.get(f.categoriaId) : null;
          return (
            <View key={f.nome} style={{ flexDirection: 'row', alignItems: 'center', gap: 10, paddingVertical: 2 }}>
              <Icone nome={iconeDaCategoria(cat?.icone)} cor={cat?.cor ?? c.apagado} tamanho={16} />
              <Text style={[fonte('500'), { flex: 1, color: c.texto, fontSize: 13.5 }]} numberOfLines={1}>
                {f.nome}
              </Text>
              <Text style={[fonte(), { color: c.apagado, fontSize: 12 }]}>dia {f.dia}</Text>
              <Text style={[fonte('600'), { color: c.texto, fontSize: 13.5 }]}>{formatarReais(f.valor)}</Text>
            </View>
          );
        })}
      </Cartao>
    </>
  );
}

/** Marca da transação no mês típico: o variável fica sem marca, para não poluir. */
const ETIQUETAS: Record<string, { texto: string; cor: (c: Paleta) => string }> = {
  Fixo: { texto: 'Fixo', cor: (c) => c.link },
  ForaDoPadrao: { texto: 'Fora do padrão', cor: (c) => c.ambar },
  RendaExtra: { texto: 'Renda extra', cor: (c) => c.verde },
};

function ItemTransacao({ t }: { t: Transacao }) {
  const c = useCores();
  const { indice, transferencias } = useCategorias();
  const cat = t.categoriaId ? indice.get(t.categoriaId) : null;
  const entrada = t.direcao === 'Entrada';
  // Caixinha, fatura e entre contas: o dinheiro só mudou de lugar
  const soMudouDeLugar = transferencias.has(t.categoriaId ?? '');
  const neutra = soMudouDeLugar || t.prevista;
  const detalhe = t.prevista ? `cai em ${diaMes(t.data)}` : soMudouDeLugar ? 'não conta como gasto' : t.conta;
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
          {t.natureza && ETIQUETAS[t.natureza] ? (
            <Text style={{ color: ETIQUETAS[t.natureza].cor(c) }}>{ETIQUETAS[t.natureza].texto} · </Text>
          ) : null}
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
