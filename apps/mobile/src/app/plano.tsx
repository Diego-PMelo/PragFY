import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useState } from 'react';
import { Pressable, Switch, Text, View } from 'react-native';

import { api, type Plano } from '@/api/client';
import { usePlano } from '@/api/consultas';
import { Aviso, Botao, Campo, Carregando, Cartao, Tela, Texto, Titulo } from '@/componentes/ui';
import { useCores, type Paleta } from '@/tema/cores';
import { mesDaqui, porcento } from '@/util/datas';
import { formatarReais, lerReais, paraCampo } from '@/util/dinheiro';

const FASES = {
  SairDoVermelho: { numero: 1, nome: 'Sair do vermelho' },
  CriarUmColchao: { numero: 2, nome: 'Criar um colchão' },
  FazerODinheiroCrescer: { numero: 3, nome: 'Fazer o dinheiro crescer' },
} as const;

export default function PlanoTela() {
  const cores = useCores();
  const plano = usePlano();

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
  const corFase = fase.numero === 1 ? cores.vermelho : fase.numero === 2 ? cores.ambar : cores.verde;
  const s = p.situacao;

  return (
    <Tela rodape={<Botao titulo="Voltar" tipo="secundario" onPress={() => router.back()} />}>
      <Titulo sub={`Fase ${fase.numero} de 3 · ${fase.nome}`}>Seu plano</Titulo>
      <Cartao cor={corFase}>
        <Texto>{p.motivoFase}</Texto>
      </Cartao>

      <Cartao>
        <Texto fraco>
          Seu mês médio · {s.origem === 'OpenFinance' ? `contas conectadas (${s.mesesComDados} ${Number(s.mesesComDados) === 1 ? 'mês' : 'meses'})` : 'o que você informou'}
        </Texto>
        <Linha rotulo="Renda" valor={formatarReais(s.rendaMensal)} />
        <Linha rotulo="Custo de vida" valor={formatarReais(s.custoDeVidaMensal)} />
        {Number(s.pagamentoDividasMensal) > 0 ? <Linha rotulo="Parcelas e juros" valor={formatarReais(s.pagamentoDividasMensal)} /> : null}
        <Linha
          rotulo={Number(s.resultadoMensal) >= 0 ? 'Sobra' : 'Falta'}
          valor={formatarReais(Math.abs(Number(s.resultadoMensal)))}
          cor={Number(s.resultadoMensal) >= 0 ? cores.verde : cores.vermelho}
        />
        {Number(s.economiasEscolhidas) > 0 ? (
          <Linha rotulo="+ Economias que você escolheu" valor={formatarReais(s.economiasEscolhidas)} cor={cores.verde} />
        ) : null}
        {s.origem === 'OpenFinance' ? (
          <Botao titulo="Onde dá para economizar" tipo="secundario" onPress={() => router.push('/economias')} />
        ) : null}
      </Cartao>

      {p.dividas ? <PlanoDividas plano={p} /> : null}
      {p.carteira ? <PlanoCarteira plano={p} /> : null}
      {p.reserva ? <PlanoReserva plano={p} /> : null}

      <Botao titulo="✦ Pergunte à IA sobre o seu plano" tipo="secundario" onPress={() => router.push({ pathname: '/perguntar', params: { sobre: `meu plano (fase ${fase.numero}: ${fase.nome})` } })} />

      <Text style={{ fontSize: 16, fontWeight: '700', color: cores.texto, marginTop: 6 }}>As 3 fases</Text>
      {Object.values(FASES).map((f) => (
        <View key={f.numero} style={{ opacity: f.numero === fase.numero ? 1 : 0.55 }}>
          <Cartao>
            <Text style={{ color: cores.texto, fontWeight: '700' }}>
              {f.numero < fase.numero ? '✓ ' : f.numero > fase.numero ? '🔒 ' : '→ '}Fase {f.numero} · {f.nome}
            </Text>
          </Cartao>
        </View>
      ))}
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
      <Cartao cor={cores.vermelho}>
        <Text style={{ color: cores.texto, fontWeight: '800', fontSize: 16 }}>Agora não é hora de investir, e tudo bem.</Text>
        <Texto fraco>Nenhum investimento rende o que o rotativo e o cheque especial cobram. Quitar a dívida cara é o melhor uso do seu dinheiro agora.</Texto>
      </Cartao>

      <Cartao>
        <Texto fraco>Livre das dívidas em</Texto>
        <Text style={{ color: cores.texto, fontSize: 28, fontWeight: '800' }}>
          {d.meses ? `~${d.meses} ${Number(d.meses) === 1 ? 'mês' : 'meses'}` : 'mais de 4 anos'}
        </Text>
        <Texto fraco>
          {d.meses ? `em ${mesDaqui(Number(d.meses))} · ` : ''}pagando {formatarReais(d.pagamentoMensal)} por mês · {formatarReais(d.jurosTotais)} de juros no caminho
        </Texto>
        {!d.meses ? <Aviso>Com esse valor, os juros crescem mais rápido do que você paga. Renegociar a dívida cara é o primeiro passo.</Aviso> : null}

        <View style={{ flexDirection: 'row', alignItems: 'flex-end', gap: 3, height: 90, marginTop: 8 }}>
          {d.saldoPorMes.filter((_, i) => i % passo === 0).map((v, i) => (
            <View key={i} style={{ flex: 1, height: `${Math.max(2, (Number(v) / maximo) * 100)}%`, backgroundColor: i === 0 ? cores.vermelho : cores.destaque, borderRadius: 3 }} />
          ))}
        </View>
        <Texto fraco>Saldo das dívidas mês a mês, de hoje até zerar.</Texto>
      </Cartao>

      <Cartao>
        <Text style={{ color: cores.texto, fontWeight: '700' }}>Como pagar</Text>
        <View style={{ flexDirection: 'row', gap: 8 }}>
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
          <Switch value={pref.usarExtra} onValueChange={(v) => salvar({ usarExtra: v })} />
        </View>
        {pref.usarExtra ? (
          <Campo rotulo="Valor do extra" keyboardType="decimal-pad" placeholder="R$ 0,00" value={extra} onChangeText={setExtra} onBlur={() => salvar({})} />
        ) : null}
        {erro ? <Aviso>{erro}</Aviso> : null}
      </Cartao>

      <Text style={{ fontSize: 16, fontWeight: '700', color: cores.texto }}>Ordem de pagamento · {formatarReais(d.totalDividas)} hoje</Text>
      {d.dividas.map((x) => (
        <Cartao key={x.id} cor={x.cara ? cores.vermelho : cores.ambar}>
          <View style={{ flexDirection: 'row', justifyContent: 'space-between', gap: 10 }}>
            <Text style={{ color: cores.texto, fontWeight: '700', flexShrink: 1 }}>{x.ordem}. {x.nome}</Text>
            <Text style={{ color: cores.texto, fontWeight: '700' }}>{formatarReais(x.saldo)}</Text>
          </View>
          <Texto fraco>
            {x.banco ? `${x.banco} · ` : ''}~{porcento(x.taxaMensal)} ao mês{x.taxaEstimada ? ' (média do mercado: o banco não informou)' : ''}
          </Texto>
          <Texto fraco>{x.quitadaNoMes ? `Quitada em ${mesDaqui(Number(x.quitadaNoMes))}` : 'Ainda não quita no prazo do plano'}</Texto>
          {x.podeRenegociar ? <Botao titulo="Como renegociar" tipo="secundario" onPress={() => router.push(`/renegociar/${x.id}`)} /> : null}
        </Cartao>
      ))}

      {d.soOMinimo.map((m) => (
        <Aviso key={m.nome}>
          Sem o plano ({m.nome}): pagando só o mínimo, em 6 meses a dívida passa de {formatarReais(m.hoje)} para cerca de {formatarReais(m.emSeisMeses)}. Os juros são maiores que o pagamento.
        </Aviso>
      ))}

      <Cartao>
        <Text style={{ color: cores.texto, fontWeight: '700' }}>Os 3 passos</Text>
        <Texto>1. Parar de aumentar a dívida: guarde o cartão e use Pix ou débito.</Texto>
        <Texto>2. Trocar a dívida cara por uma mais barata (veja &quot;Como renegociar&quot;).</Texto>
        <Texto>3. Quitar na ordem: cada dívida quitada libera dinheiro para a próxima.</Texto>
      </Cartao>
    </>
  );
}

function PlanoReserva({ plano }: { plano: Plano }) {
  const cores = useCores();
  const r = plano.reserva!;
  const naFase2 = plano.fase === 'CriarUmColchao';
  return (
    <>
      {naFase2 ? (
        <Cartao cor={cores.ambar}>
          <Text style={{ color: cores.texto, fontWeight: '800', fontSize: 16 }}>Antes de investir, um colchão para os imprevistos.</Text>
          <Texto fraco>Sem reserva, qualquer emergência vira dívida no cartão. A reserva é o que te protege de voltar para o vermelho.</Texto>
        </Cartao>
      ) : (
        <Text style={{ fontSize: 16, fontWeight: '700', color: cores.texto }}>Reserva de emergência</Text>
      )}
      <Cartao>
        <Texto fraco>Guardar por mês</Texto>
        <Text style={{ color: cores.texto, fontSize: 26, fontWeight: '800' }}>{formatarReais(r.guardarPorMes)}</Text>
        <Texto fraco>{formatarReais(r.reservaAtual)} guardados hoje</Texto>
      </Cartao>
      {r.metas.map((m) => (
        <Cartao key={m.nome}>
          <View style={{ flexDirection: 'row', justifyContent: 'space-between' }}>
            <Text style={{ color: cores.texto, fontWeight: '700' }}>{m.nome}</Text>
            <Text style={{ color: cores.texto, fontWeight: '700' }}>{formatarReais(m.valor)}</Text>
          </View>
          <View style={{ height: 8, borderRadius: 4, backgroundColor: cores.elevado, overflow: 'hidden' }}>
            <View style={{ height: 8, width: `${Number(m.progresso) * 100}%`, backgroundColor: cores.verde }} />
          </View>
          <Texto fraco>
            {m.descricao}{' '}
            {Number(m.progresso) >= 1 ? '✓ Pronta' : m.mesesParaChegar ? `· ~${m.mesesParaChegar} ${Number(m.mesesParaChegar) === 1 ? 'mês' : 'meses'} (${mesDaqui(Number(m.mesesParaChegar))})` : '· sem sobra no mês, ainda não dá para prever'}
          </Texto>
        </Cartao>
      ))}
      <Texto fraco>A reserva costuma ficar em renda fixa com resgate no mesmo dia e risco muito baixo. O PragFy explica as opções; você escolhe onde.</Texto>
    </>
  );
}

function PlanoCarteira({ plano }: { plano: Plano }) {
  const cores = useCores();
  const c = plano.carteira!;
  const perfis = { Conservador: 'Conservador', Moderado: 'Moderado', Arrojado: 'Arrojado' } as Record<string, string>;
  return (
    <>
      <Cartao cor={cores.verde}>
        <Texto fraco>Sobra do mês</Texto>
        <Text style={{ color: cores.texto, fontSize: 26, fontWeight: '800' }}>{formatarReais(c.sobraDoMes)}</Text>
        <Linha rotulo="Para a reserva" valor={formatarReais(c.aporteReserva)} />
        <Linha rotulo="Para a carteira" valor={formatarReais(c.aporteCarteira)} />
      </Cartao>
      <Cartao>
        <Text style={{ color: cores.texto, fontWeight: '700' }}>Carteira de longo prazo · perfil {perfis[c.perfil] ?? c.perfil}</Text>
        <View style={{ flexDirection: 'row', height: 14, borderRadius: 7, overflow: 'hidden' }}>
          {c.fatias.map((f) => (
            <View key={f.classe.id} style={{ flex: Number(f.percentual), backgroundColor: f.classe.cor }} />
          ))}
        </View>
        {c.fatias.map((f) => (
          <View key={f.classe.id} style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
            <View style={{ width: 10, height: 10, borderRadius: 5, backgroundColor: f.classe.cor }} />
            <Text style={{ color: cores.texto, flex: 1 }}>{f.classe.nome}</Text>
            <Text style={{ color: cores.texto2, width: 44, textAlign: 'right' }}>{f.percentual}%</Text>
            <Text style={{ color: cores.texto, fontWeight: '600', width: 110, textAlign: 'right' }}>{formatarReais(f.valorDoMes)}</Text>
          </View>
        ))}
      </Cartao>
      {c.ajustes.map((a) => (
        <Aviso key={a} tipo="info">{a}</Aviso>
      ))}
      <Texto fraco>O PragFy não indica produtos nem movimenta seu dinheiro. Mostra a proporção por classe e explica cada opção para você escolher.</Texto>
    </>
  );
}

function Segmento({ ativo, titulo, sub, onPress, cores }: { ativo: boolean; titulo: string; sub: string; onPress: () => void; cores: Paleta }) {
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityState={{ selected: ativo }}
      onPress={onPress}
      style={{ flex: 1, padding: 10, borderRadius: 12, borderWidth: 1, borderColor: ativo ? cores.destaque : cores.borda, backgroundColor: ativo ? cores.destaque : cores.cartao }}>
      <Text style={{ color: ativo ? '#fff' : cores.texto, fontWeight: '700', fontSize: 14 }}>{titulo}</Text>
      <Text style={{ color: ativo ? '#dfe3ff' : cores.apagado, fontSize: 12 }}>{sub}</Text>
    </Pressable>
  );
}

function Linha({ rotulo, valor, cor }: { rotulo: string; valor: string; cor?: string }) {
  const cores = useCores();
  return (
    <View style={{ flexDirection: 'row', justifyContent: 'space-between', gap: 12 }}>
      <Text style={{ color: cores.texto2, fontSize: 14 }}>{rotulo}</Text>
      <Text style={{ color: cor ?? cores.texto, fontSize: 14, fontWeight: '600' }}>{valor}</Text>
    </View>
  );
}
