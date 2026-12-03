import { useQueryClient } from '@tanstack/react-query';
import { router, type Href } from 'expo-router';
import { useState } from 'react';

import { api, type Notificacao, type Plano } from '@/api/client';
import { chaves, useConexoes, useDiagnostico, useEu, useExtrato, useIA, useLeitura, useNotificacoes, usePlano } from '@/api/consultas';
import { AvisoPendente, CartaoDestaque, IndicadorFase, ItemAcao, Saldos, Saudacao, Secao } from '@/componentes/blocos';
import type { NomeIcone } from '@/componentes/icone';
import { Carregando, Tela } from '@/componentes/ui';
import { mesAtual, nomeDoMes } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

export default function Inicio() {
  const qc = useQueryClient();
  const eu = useEu();
  const ia = useIA();
  const diagnostico = useDiagnostico();
  const conexoes = useConexoes();
  const mes = mesAtual();
  const extrato = useExtrato(mes);
  const notificacoes = useNotificacoes();
  const plano = usePlano();
  const leitura = useLeitura();
  const [verLidas, setVerLidas] = useState(false);

  if (eu.isPending || diagnostico.isPending || conexoes.isPending) return <Carregando />;

  const temBanco = (conexoes.data?.length ?? 0) > 0;
  // Com a IA desligada, os avisos dela (análise do mês) também somem
  const avisos = (notificacoes.data ?? []).filter((n) => ia.ligada || n.tipo !== 'analise-mensal');
  const naoLidas = avisos.filter((n) => !n.lida);
  const mostrados = verLidas ? avisos.slice(0, 10) : naoLidas;

  const abrirAviso = async (n: Notificacao) => {
    if (!n.lida) {
      await api.POST('/api/notificacoes/{id}/lida', { params: { path: { id: n.id } } });
      await qc.invalidateQueries({ queryKey: chaves.notificacoes });
    }
    if (n.link) router.push(n.link as Href);
  };

  const e = extrato.data;
  const resultado = Number(e?.resultado ?? 0);
  const p = plano.data;
  const juros = Number(p?.dividas?.jurosTotais ?? 0);

  return (
    <Tela>
      <Saudacao nome={eu.data?.nome} naoLidas={naoLidas.length} onSino={() => setVerLidas((v) => !v)} />

      {mostrados.map((n) => {
        const visual = visualDoAviso(n.tipo);
        return <AvisoPendente key={n.id} titulo={n.titulo} texto={n.texto} tom={visual.tom} icone={visual.icone} onPress={() => abrirAviso(n)} />;
      })}

      {temBanco && e ? (
        <>
          <CartaoDestaque
            rotulo={`Resultado de ${nomeDoMes(mes).split(' ')[0].toLowerCase()}`}
            valor={`${resultado < 0 ? '−' : ''}${formatarReais(Math.abs(resultado))}`}
            degrade={resultado < 0 ? 'vermelho' : 'azul'}
            nota={
              (resultado < 0
                ? 'Até agora saiu mais do que entrou neste mês. Caixinha e transferências entre suas contas não contam.'
                : 'Até agora entrou mais do que saiu neste mês.') +
              (Number(e.guardado) > 0 ? ` Você guardou ${formatarReais(e.guardado)} na caixinha.` : '')
            }
            blocos={[
              { icone: 'arrow-down-circle-outline', rotulo: 'Entrou', valor: formatarReais(e.entradas) },
              { icone: 'arrow-up-circle-outline', rotulo: 'Saiu', valor: formatarReais(e.saidas) },
            ]}
            onPress={() => router.push('/gastos')}
          />
          <Saldos />
        </>
      ) : (
        <ItemAcao
          icone="business-outline"
          tom="azul"
          titulo="Conecte seus bancos"
          texto="Pelo Meu Pluggy, seus gastos e receitas entram sozinhos, já categorizados."
          onPress={() => router.push('/conexoes')}
        />
      )}

      {p ? (
        <IndicadorFase fase={numeroDaFase(p)} progresso={progressoDaFase(p)} proximoPasso={proximoPasso(p)} onPress={() => router.push('/plano')} />
      ) : !diagnostico.data ? (
        <ItemAcao
          icone="clipboard-outline"
          tom="verde"
          titulo="Faça o diagnóstico"
          texto="Algumas perguntas sobre renda, gastos e dívidas para montar o seu plano."
          onPress={() => router.push('/diagnostico')}
        />
      ) : null}

      {p?.dividas && !p.dividas.meses ? (
        <ItemAcao
          icone="flame-outline"
          tom="vermelho"
          titulo="Os juros crescem mais rápido do que você paga"
          texto="Com o valor de hoje, a dívida não diminui. Veja no plano como renegociar a mais cara."
          onPress={() => router.push('/plano')}
        />
      ) : juros > 0 && p?.dividas ? (
        <ItemAcao
          icone="flame-outline"
          tom="vermelho"
          titulo={`${formatarReais(juros)} de juros até quitar`}
          texto="É o que as dívidas ainda vão custar no plano atual. Renegociar a mais cara diminui esse valor."
          onPress={() => router.push('/plano')}
        />
      ) : null}

      {ia.ligada && diagnostico.data ? (
        <>
          <Secao titulo="Inteligência artificial" />
          <ItemAcao
            ia
            icone="sparkles-outline"
            tom="violeta"
            titulo={leitura.data ? leitura.data.titulo : 'Leitura do seu diagnóstico'}
            texto={leitura.data ? `Primeiro passo: ${leitura.data.primeiroPasso}` : 'A IA explica sua situação em palavras simples.'}
            onPress={() => router.push('/leitura')}
          />
          {temBanco ? (
            <ItemAcao
              ia
              icone="cut-outline"
              tom="violeta"
              titulo="Onde dá para economizar"
              texto="Sem mexer no essencial · veja onde"
              onPress={() => router.push('/economias')}
            />
          ) : null}
          <ItemAcao icone="bar-chart-outline" tom="violeta" titulo="Análises do mês" texto="O que mudou de um mês para o outro" onPress={() => router.push('/analises')} />
          <ItemAcao icone="chatbubbles-outline" tom="violeta" titulo="Pergunte à IA" texto="Tire dúvidas sobre o seu dinheiro" onPress={() => router.push('/perguntar')} />
        </>
      ) : null}
    </Tela>
  );
}

function visualDoAviso(tipo: string): { tom: 'ambar' | 'violeta' | 'vermelho'; icone: NomeIcone } {
  if (tipo === 'a-classificar') return { tom: 'ambar', icone: 'help-circle-outline' };
  if (tipo === 'analise-mensal') return { tom: 'violeta', icone: 'sparkles-outline' };
  return { tom: 'vermelho', icone: 'alert-circle-outline' };
}

function numeroDaFase(p: Plano): 1 | 2 | 3 {
  return p.fase === 'SairDoVermelho' ? 1 : p.fase === 'CriarUmColchao' ? 2 : 3;
}

/** Na fase 2, quanto da reserva já existe; nas outras, a API ainda não mede o avanço. */
function progressoDaFase(p: Plano): number {
  if (p.fase === 'CriarUmColchao') {
    const meta = Number(p.situacao.metaReserva);
    return meta > 0 ? Number(p.situacao.reservaAtual) / meta : 0;
  }
  return p.fase === 'SairDoVermelho' ? 0.04 : 1;
}

function proximoPasso(p: Plano): string {
  if (p.dividas) {
    return p.dividas.meses
      ? `pagar primeiro a dívida mais cara. Livre das dívidas em ~${p.dividas.meses} meses.`
      : 'renegociar a dívida mais cara: com o valor de hoje, os juros crescem mais do que você paga.';
  }
  if (p.carteira) return `investir ${formatarReais(p.carteira.aporteCarteira)} por mês.`;
  if (p.reserva) return `guardar ${formatarReais(p.reserva.guardarPorMes)} por mês na reserva.`;
  return 'abrir o plano.';
}
