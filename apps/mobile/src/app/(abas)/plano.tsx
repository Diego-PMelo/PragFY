import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useState } from 'react';
import { Pressable, Switch, Text, View } from 'react-native';

import { api, type Plano } from '@/api/client';
import { useIA, usePlano } from '@/api/consultas';
import { Cabecalho, IndicadorFase } from '@/componentes/blocos';
import { MesNormal } from '@/componentes/dinheiro';
import { SeloIA } from '@/componentes/ia';
import { Icone } from '@/componentes/icone';
import { Aviso, Botao, Campo, Carregando, Cartao, Grupo, Pergunta, Tela, Texto, Titulo } from '@/componentes/ui';
import { useCores, type Paleta } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { mesCurto, mesDaqui, porcento } from '@/util/datas';
import { formatarReais, lerReais, paraCampo } from '@/util/dinheiro';
import { numeroDaFase, progressoDaFase, proximoPasso } from '@/util/fase';

const FASES = {
  SairDoVermelho: { numero: 1, nome: 'Sair do vermelho', tom: 'vermelho', icone: 'pause-circle-outline', titulo: 'Agora não é hora de investir, e tudo bem.' },
  CriarUmColchao: { numero: 2, nome: 'Criar um colchão', tom: 'ambar', icone: 'umbrella-outline', titulo: 'Antes de investir, um colchão para os imprevistos.' },
  FazerODinheiroCrescer: { numero: 3, nome: 'Fazer o dinheiro crescer', tom: 'verde', icone: 'trending-up', titulo: 'Hora de fazer o dinheiro crescer.' },
} as const;

export default function PlanoTela() {
  const cores = useCores();
  const plano = usePlano();
  const ia = useIA();

  if (plano.isPending) return <Carregando />;
  if (plano.isError) return <Tela><Aviso>Não foi possível montar o plano: {plano.error.message}</Aviso></Tela>;
  if (!plano.data) {
    return (
      <Tela>
        <Titulo sub="O PragFy precisa do seu diagnóstico para montar o plano.">Seu plano</Titulo>
        <Botao titulo="Fazer o diagnóstico" onPress={() => router.push('/diagnostico')} />
      </Tela>
    );
  }

  const p = plano.data;
  const fase = FASES[p.fase as keyof typeof FASES];
  const s = p.situacao;
  const c = s.composicao;
  const porPadroes = !!c?.porPadroes && c.destinos.length > 0;
  const perguntar = () => router.push({ pathname: '/perguntar', params: { sobre: `meu plano (fase ${fase.numero}: ${fase.nome})` } });

  return (
    <Tela>
      <Cabecalho
        titulo="Seu plano"
        direita={
          ia.ligada ? (
            <Pressable accessibilityRole="button" accessibilityLabel="Pergunte à IA sobre o seu plano" onPress={perguntar} hitSlop={8}>
              <SeloIA />
            </Pressable>
          ) : null
        }
      />
      <IndicadorFase fase={numeroDaFase(p)} progresso={progressoDaFase(p)} motivo={p.motivoFase} proximoPasso={proximoPasso(p)} />
      {p.rendaExtra ? (
        <Aviso tipo="info">
          Nos últimos {p.rendaExtra.meses} meses entraram {formatarReais(p.rendaExtra.total)} de 13º, férias e saque-aniversário do FGTS. Não contam no mês normal. {p.rendaExtra.sugestao}
        </Aviso>
      ) : null}

      <Cartao>
        <Text style={[fonte('700'), { color: cores.texto, fontSize: 15 }]}>Num mês normal</Text>
        <Texto fraco>
          {s.origem === 'OpenFinance'
            ? `Pelo que se repete nas suas contas (${s.mesesComDados} ${Number(s.mesesComDados) === 1 ? 'mês' : 'meses'})`
            : 'Pelo que você informou no diagnóstico'}
        </Texto>
        {porPadroes ? (
          <MesNormal destinos={c!.destinos} renda={Number(s.rendaMensal)} />
        ) : (
          <>
            <Linha rotulo="Renda" valor={formatarReais(s.rendaMensal)} />
            <Linha rotulo="Custo de vida" valor={formatarReais(s.custoDeVidaMensal)} />
            {Number(s.pagamentoDividasMensal) > 0 ? <Linha rotulo="Parcelas e juros" valor={formatarReais(s.pagamentoDividasMensal)} /> : null}
            <Linha
              rotulo={Number(s.resultadoMensal) >= 0 ? 'Sobra' : 'Falta'}
              valor={formatarReais(Math.abs(Number(s.resultadoMensal)))}
              cor={Number(s.resultadoMensal) >= 0 ? cores.verde : cores.vermelho}
            />
          </>
        )}
        {Number(s.economiasEscolhidas) > 0 ? (
          <Linha rotulo="+ Economias que você escolheu" valor={formatarReais(s.economiasEscolhidas)} cor={cores.verde} />
        ) : null}
        {porPadroes ? <ComoChegamos plano={p} /> : null}
        {s.origem === 'OpenFinance' && ia.ligada ? (
          <Botao titulo="✦ Onde dá para economizar" tipo="suave" onPress={() => router.push('/economias')} />
        ) : null}
      </Cartao>

      {p.dividas ? <PlanoDividas plano={p} /> : null}
      {p.carteira ? <PlanoCarteira plano={p} /> : null}
      {p.reserva ? <PlanoReserva plano={p} /> : null}
    </Tela>
  );
}

function PlanoDividas({ plano }: { plano: Plano }) {
  const cores = useCores();
  const qc = useQueryClient();
  const d = plano.dividas!;
  const pref = plano.preferencias;
  const [pagamento, setPagamento] = useState(paraCampo(pref.pagamentoMensal));
  const [extra, setExtra] = useState(paraCampo(pref.valorExtra));
  const [erro, setErro] = useState<string | null>(null);
  const [ajustar, setAjustar] = useState(false);

  const salvar = async (mudancas: Partial<{ estrategia: string; usarExtra: boolean; valorExtra: number | null; pagamentoMensal: number | null }>) => {
    setErro(null);
    const valorPagamento = lerReais(pagamento);
    const valorExtra = lerReais(extra);
    if (Number.isNaN(valorPagamento) || Number.isNaN(valorExtra)) {
      setErro('Use valores como 800 ou 1.250,50.');
      return;
    }
    const corpo = {
      estrategia: pref.estrategia,
      usarExtra: pref.usarExtra,
      valorExtra: valorExtra,
      pagamentoMensal: valorPagamento,
      ...mudancas,
    } as { estrategia: 'MaiorJuros' | 'MenorDivida'; usarExtra: boolean; valorExtra: number | null; pagamentoMensal: number | null };
    const { response } = await api.PUT('/api/plano/preferencias', { body: corpo });
    if (!response.ok) setErro(`Não foi possível salvar (${response.status}).`);
    await qc.invalidateQueries({ queryKey: ['plano'] });
  };

  const maximo = Math.max(...d.saldoPorMes.map(Number), 1);
  const passo = Math.max(1, Math.ceil(d.saldoPorMes.length / 24));

  return (
    <>
      <Cartao>
        <Texto fraco>Livre das dívidas em</Texto>
        <Text style={{ ...fonte(), color: cores.texto, fontSize: 40, letterSpacing: -1, ...fonte('800') }}>
          {d.meses ? `~${d.meses} ${Number(d.meses) === 1 ? 'mês' : 'meses'}` : 'mais de 4 anos'}
        </Text>
        <Texto fraco>
          {d.meses ? `em ${mesDaqui(Number(d.meses))} · ` : ''}pagando {formatarReais(d.pagamentoMensal)} por mês{d.meses ? ` · ${formatarReais(d.jurosTotais)} de juros no caminho` : ''}
        </Texto>
        {!d.meses ? <Aviso>Com esse valor, os juros crescem mais rápido do que você paga. Renegociar a dívida cara é o primeiro passo.</Aviso> : null}

        <View style={{ flexDirection: 'row', alignItems: 'flex-end', gap: 3, height: 90, marginTop: 8 }}>
          {d.saldoPorMes.filter((_, i) => i % passo === 0).map((v, i) => (
            <View
              key={i}
              style={{
                flex: 1,
                height: `${Math.max(2, (Number(v) / maximo) * 100)}%`,
                backgroundColor: Number(v) <= 0 ? cores.verde : cores.vermelho,
                backgroundImage: Number(v) <= 0 ? undefined : 'linear-gradient(180deg, #e05252, #f59e0b)',
                borderTopLeftRadius: 5,
                borderTopRightRadius: 5,
                borderBottomLeftRadius: 2,
                borderBottomRightRadius: 2,
              }}
            />
          ))}
        </View>
        <Texto fraco>Saldo das dívidas mês a mês, de hoje até zerar.</Texto>
        <Pressable
          accessibilityRole="button"
          accessibilityState={{ expanded: ajustar }}
          onPress={() => setAjustar((v) => !v)}
          hitSlop={6}
          style={({ pressed }) => ({ flexDirection: 'row', alignItems: 'center', gap: 6, paddingTop: 12, borderTopWidth: 1, borderTopColor: cores.borda, opacity: pressed ? 0.6 : 1 })}>
          <Icone nome="options-outline" cor={cores.link} tamanho={16} />
          <Text style={[fonte('600'), { flex: 1, color: cores.link, fontSize: 14 }]}>Ajustar como pagar</Text>
          <Icone nome={ajustar ? 'chevron-up' : 'chevron-down'} cor={cores.link} tamanho={16} />
        </Pressable>
      </Cartao>
      {ajustar ? (
      <Cartao>
        <Text style={{ ...fonte(), color: cores.texto, ...fonte('700') }}>Como pagar</Text>
        <View style={{ flexDirection: 'row', gap: 6, padding: 6, borderRadius: 16, backgroundColor: cores.input }}>
          <Segmento ativo={pref.estrategia === 'MaiorJuros'} titulo="Maior juros primeiro" sub="economiza mais" onPress={() => salvar({ estrategia: 'MaiorJuros' })} cores={cores} />
          <Segmento ativo={pref.estrategia === 'MenorDivida'} titulo="Menor dívida primeiro" sub="motiva mais" onPress={() => salvar({ estrategia: 'MenorDivida' })} cores={cores} />
        </View>
        {d.mesesComOutraEstrategia && d.mesesComOutraEstrategia !== d.meses ? (
          <Texto fraco>Com a outra estratégia: ~{d.mesesComOutraEstrategia} meses.</Texto>
        ) : null}

        <Campo
          rotulo={`Quanto pagar por mês (o PragFy sugere ${formatarReais(d.pagamentoSugerido)})`}
          placeholder={paraCampo(d.pagamentoSugerido)}
          keyboardType="decimal-pad"
          value={pagamento}
          onChangeText={setPagamento}
          onBlur={() => salvar({})}
        />
        <View style={{ flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', gap: 10 }}>
          <View style={{ flex: 1 }}>
            <Texto>Usar um dinheiro extra no 1º mês</Texto>
            <Texto fraco>Como a 1ª parcela do 13º.{d.mesesSemOExtra ? ` Sem ele: ~${d.mesesSemOExtra} meses.` : ''}</Texto>
          </View>
          <Switch
            value={pref.usarExtra}
            onValueChange={(v) => salvar({ usarExtra: v })}
            trackColor={{ false: 'rgba(122, 119, 154, 0.35)', true: cores.destaqueForte }}
            thumbColor="#fff"
          />
        </View>
        {pref.usarExtra ? (
          <Campo rotulo="Valor do extra" keyboardType="decimal-pad" placeholder="R$ 0,00" value={extra} onChangeText={setExtra} onBlur={() => salvar({})} />
        ) : null}
        {erro ? <Aviso>{erro}</Aviso> : null}
      </Cartao>
      ) : null}

      <Grupo titulo="Ordem de pagamento" total={`${formatarReais(d.totalDividas)} hoje`} recuo={56}>
        {d.dividas.map((x) => {
          const cor = x.cara ? cores.vermelho : cores.ambar;
          return (
            <View key={x.id} style={{ flexDirection: 'row', gap: 12, paddingVertical: 12, paddingHorizontal: 14 }}>
              <View style={{ width: 30, height: 30, borderRadius: 15, alignItems: 'center', justifyContent: 'center', backgroundColor: x.cara ? cores.vermelhoSuave : cores.ambarSuave }}>
                <Text style={[fonte('800'), { color: cor, fontSize: 14 }]}>{x.ordem}</Text>
              </View>
              <View style={{ flex: 1, minWidth: 0, gap: 2 }}>
                <View style={{ flexDirection: 'row', gap: 10 }}>
                  <Text style={[fonte('600'), { flex: 1, color: cores.texto, fontSize: 14.5 }]}>{x.nome}</Text>
                  <Text style={[fonte('700'), { color: cores.texto, fontSize: 14.5 }]}>{formatarReais(x.saldo)}</Text>
                </View>
                <Text style={[fonte(), { color: cores.apagado, fontSize: 12.5, lineHeight: 17 }]}>
                  {x.banco ? `${x.banco} · ` : ''}~{porcento(x.taxaMensal)} ao mês{x.taxaEstimada ? ' (média do mercado: o banco não informou)' : ''}
                </Text>
                <Text style={[fonte('500'), { color: x.quitadaNoMes ? cores.texto2 : cor, fontSize: 12.5 }]}>
                  {x.quitadaNoMes ? `Quitada em ${mesDaqui(Number(x.quitadaNoMes))}` : 'Ainda não quita no prazo do plano'}
                </Text>
                {x.podeRenegociar ? (
                  <Pressable accessibilityRole="link" onPress={() => router.push(`/renegociar/${x.id}`)} hitSlop={8} style={{ flexDirection: 'row', alignItems: 'center', gap: 4, marginTop: 6 }}>
                    <Text style={[fonte('600'), { color: cores.link, fontSize: 13.5 }]}>Como renegociar</Text>
                    <Icone nome="chevron-forward" cor={cores.link} tamanho={14} />
                  </Pressable>
                ) : null}
              </View>
            </View>
          );
        })}
      </Grupo>

      {d.soOMinimo.map((m) => (
        <Aviso key={m.nome}>
          Sem o plano ({m.nome}): pagando só o mínimo, em 6 meses a dívida passa de {formatarReais(m.hoje)} para cerca de {formatarReais(m.emSeisMeses)}. Os juros são maiores que o pagamento.
        </Aviso>
      ))}

      <Grupo titulo="Os 3 passos" recuo={56}>
        {[
          'Parar de aumentar a dívida: guarde o cartão e use Pix ou débito.',
          'Trocar a dívida cara por uma mais barata (veja "Como renegociar").',
          'Quitar na ordem: cada dívida quitada libera dinheiro para a próxima.',
        ].map((passo, i) => (
          <View key={i} style={{ flexDirection: 'row', alignItems: 'center', gap: 12, paddingVertical: 12, paddingHorizontal: 14 }}>
            <View style={{ width: 30, height: 30, borderRadius: 15, alignItems: 'center', justifyContent: 'center', backgroundColor: cores.destaqueSuave }}>
              <Text style={[fonte('800'), { color: cores.link, fontSize: 14 }]}>{i + 1}</Text>
            </View>
            <Text style={[fonte(), { flex: 1, color: cores.texto, fontSize: 14, lineHeight: 20 }]}>{passo}</Text>
          </View>
        ))}
      </Grupo>
    </>
  );
}

function PlanoReserva({ plano }: { plano: Plano }) {
  const cores = useCores();
  const r = plano.reserva!;
  const completa = r.metas[r.metas.length - 1];
  const alvo = Math.max(1, Number(completa?.valor ?? 1));
  const atual = Number(r.reservaAtual);
  return (
    <Cartao>
      <View style={{ flexDirection: 'row', justifyContent: 'space-between', alignItems: 'baseline' }}>
        <Text style={[fonte('700'), { color: cores.texto, fontSize: 15 }]}>Reserva para imprevistos</Text>
        <Text style={[fonte('700'), { color: cores.verde, fontSize: 15 }]}>{formatarReais(atual)}</Text>
      </View>
      <Texto fraco>
        {completa && Number(completa.progresso) >= 1
          ? 'Completa: cobre os imprevistos de alguns meses.'
          : `Guardando ${formatarReais(r.guardarPorMes)} por mês.${
              completa?.mesesParaChegar
                ? ` Completa em ~${completa.mesesParaChegar} ${Number(completa.mesesParaChegar) === 1 ? 'mês' : 'meses'} (${mesDaqui(Number(completa.mesesParaChegar))}).`
                : ''
            }`}
      </Texto>
      <View style={{ height: 22, justifyContent: 'center' }}>
        <View style={{ height: 8, borderRadius: 4, backgroundColor: cores.elevado, overflow: 'hidden' }}>
          <View style={{ height: 8, width: `${Math.min(100, (atual / alvo) * 100)}%`, backgroundColor: cores.verde }} />
        </View>
        {r.metas.map((m) => (
          <View
            key={m.nome}
            style={{ position: 'absolute', left: `${Math.min(99, (Number(m.valor) / alvo) * 100)}%`, width: 2, height: 16, marginLeft: -1, backgroundColor: cores.texto2 }}
          />
        ))}
      </View>
      {r.metas.map((m) => (
        <View key={m.nome} style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
          <Icone nome={Number(m.progresso) >= 1 ? 'checkmark-circle' : 'ellipse-outline'} cor={Number(m.progresso) >= 1 ? cores.verde : cores.apagado} tamanho={16} />
          <Text style={[fonte('500'), { flex: 1, color: cores.texto, fontSize: 13.5 }]}>{m.nome}</Text>
          <Text style={[fonte('600'), { color: cores.texto, fontSize: 13.5 }]}>{formatarReais(m.valor)}</Text>
        </View>
      ))}
      <Texto fraco>A reserva costuma ficar em renda fixa com resgate no mesmo dia e risco muito baixo. O PragFy explica as opções; você escolhe onde.</Texto>
    </Cartao>
  );
}

function PlanoCarteira({ plano }: { plano: Plano }) {
  const cores = useCores();
  const c = plano.carteira!;
  const perfis = { Conservador: 'Conservador', Moderado: 'Moderado', Arrojado: 'Arrojado' } as Record<string, string>;
  return (
    <>
      <Cartao>
        <Text style={{ ...fonte(), color: cores.texto, ...fonte('700') }}>Carteira de longo prazo · perfil {perfis[c.perfil] ?? c.perfil}</Text>
        <Texto fraco>
          Da sobra do mês, {formatarReais(c.aporteCarteira)} para a carteira
          {Number(c.aporteReserva) > 0 ? ` e ${formatarReais(c.aporteReserva)} para a reserva` : ''}.
        </Texto>
        <View style={{ flexDirection: 'row', height: 14, borderRadius: 7, overflow: 'hidden' }}>
          {c.fatias.map((f) => (
            <View key={f.classe.id} style={{ flex: Number(f.percentual), backgroundColor: f.classe.cor }} />
          ))}
        </View>
        {c.fatias.map((f) => (
          <View key={f.classe.id} style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
            <View style={{ width: 10, height: 10, borderRadius: 5, backgroundColor: f.classe.cor }} />
            <Text style={{ ...fonte(), color: cores.texto, flex: 1 }}>{f.classe.nome}</Text>
            <Text style={{ ...fonte(), color: cores.texto2, width: 44, textAlign: 'right' }}>{f.percentual}%</Text>
            <Text style={{ ...fonte(), color: cores.texto, ...fonte('600'), width: 110, textAlign: 'right' }}>{formatarReais(f.valorDoMes)}</Text>
          </View>
        ))}
        <Texto fraco>O PragFy não indica produtos nem movimenta seu dinheiro. Mostra a proporção por classe e explica cada opção para você escolher.</Texto>
      </Cartao>
      {c.ajustes.map((a) => (
        <Aviso key={a} tipo="info">{a}</Aviso>
      ))}
    </>
  );
}

function Segmento({ ativo, titulo, sub, onPress, cores }: { ativo: boolean; titulo: string; sub: string; onPress: () => void; cores: Paleta }) {
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityState={{ selected: ativo }}
      onPress={onPress}
      style={{ flex: 1, padding: 10, borderRadius: 12, alignItems: 'center', backgroundColor: ativo ? cores.destaqueForte : cores.input }}>
      <Text style={{ ...fonte(), color: ativo ? '#fff' : cores.texto, ...fonte('700'), fontSize: 14 }}>{titulo}</Text>
      <Text style={{ ...fonte(), color: ativo ? '#dfe3ff' : cores.apagado, fontSize: 12 }}>{sub}</Text>
    </Pressable>
  );
}

/**
 * O que o PragFy considerou fixo (aparece em pelo menos 2 de cada 3 meses) e o que ficou de fora do mês típico.
 * Para corrigir, o usuário toca na transação em Gastos.
 */
function ComoChegamos({ plano }: { plano: Plano }) {
  const cores = useCores();
  const [aberto, setAberto] = useState(false);
  const c = plano.situacao.composicao!;
  const meses = Number(c.meses);
  const entradas = c.fixos.filter((f) => f.direcao === 'Entrada');
  const saidas = c.fixos.filter((f) => f.direcao === 'Saida');
  const fora = c.foraDoPadrao.slice(0, 8);

  const Item = ({ nome, valor, sub, cor }: { nome: string; valor: string; sub?: string; cor?: string }) => (
    <View style={{ flexDirection: 'row', alignItems: 'center', gap: 10, paddingVertical: 3 }}>
      <View style={{ flex: 1 }}>
        <Text style={[fonte('500'), { color: cores.texto, fontSize: 13.5 }]} numberOfLines={1}>
          {nome}
        </Text>
        {sub ? <Text style={[fonte(), { color: cores.apagado, fontSize: 12 }]}>{sub}</Text> : null}
      </View>
      <Text style={[fonte('600'), { color: cor ?? cores.texto, fontSize: 13.5 }]}>{valor}</Text>
    </View>
  );
  const presenca = (n: number | string) => `em ${n} de ${meses} meses`;

  return (
    <View style={{ gap: 8 }}>
      <Pressable
        accessibilityRole="button"
        accessibilityState={{ expanded: aberto }}
        onPress={() => setAberto(!aberto)}
        style={{ flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', paddingVertical: 4 }}>
        <Text style={[fonte('600'), { color: cores.link, fontSize: 13.5 }]}>Como o PragFy chegou nesses números</Text>
        <Text style={[fonte('600'), { color: cores.link, fontSize: 13.5 }]}>{aberto ? '−' : '+'}</Text>
      </Pressable>
      {aberto ? (
        <View style={{ gap: 10 }}>
          <Texto fraco>
            O mês normal usa o que se repete em pelo menos 2 de cada 3 meses, com o valor de sempre. O que sai muito do normal fica de fora, assim
            como 13º, férias e saque-aniversário do FGTS. Se algo estiver errado, toque na transação no Extrato e ajuste.
          </Texto>
          {entradas.length ? (
            <View>
              <Pergunta>Entra todo mês</Pergunta>
              {entradas.map((f) => (
                <Item key={f.chave} nome={f.nome} sub={presenca(f.mesesPresentes)} valor={formatarReais(f.valorTipico)} cor={cores.verde} />
              ))}
            </View>
          ) : null}
          {saidas.length ? (
            <View>
              <Pergunta>Sai todo mês</Pergunta>
              {saidas.map((f) => (
                <Item key={f.chave} nome={f.nome} sub={`${presenca(f.mesesPresentes)} · por volta do dia ${f.diaTipico}`} valor={formatarReais(f.valorTipico)} />
              ))}
            </View>
          ) : null}
          {fora.length ? (
            <View>
              <Pergunta>Ficou fora do mês normal</Pergunta>
              {fora.map((f, i) => (
                <Item
                  key={`${f.mes}-${f.nome}-${i}`}
                  nome={f.nome}
                  sub={`${mesCurto(f.mes)} · ${f.direcao === 'Entrada' ? 'entrou' : 'saiu'} fora do normal`}
                  valor={formatarReais(f.valor)}
                  cor={cores.apagado}
                />
              ))}
            </View>
          ) : null}
        </View>
      ) : null}
    </View>
  );
}

function Linha({ rotulo, valor, cor }: { rotulo: string; valor: string; cor?: string }) {
  const cores = useCores();
  return (
    <View style={{ flexDirection: 'row', justifyContent: 'space-between', gap: 12 }}>
      <Text style={{ ...fonte(), color: cores.texto2, fontSize: 14 }}>{rotulo}</Text>
      <Text style={{ ...fonte(), color: cor ?? cores.texto, fontSize: 14, ...fonte('600') }}>{valor}</Text>
    </View>
  );
}
