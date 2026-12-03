import { useQueryClient } from '@tanstack/react-query';
import { router, type Href } from 'expo-router';
import { useState } from 'react';

import { api, type Notificacao } from '@/api/client';
import { chaves, useConexoes, useDiagnostico, useEu, useExtrato, useIA, useLeitura, useNotificacoes, usePlano } from '@/api/consultas';
import { AvisoPendente, IndicadorFase, ItemAcao, Saudacao } from '@/componentes/blocos';
import { Dividas, ResumoDoMes, SaldoNaConta, SeletorDeMes } from '@/componentes/dinheiro';
import type { NomeIcone } from '@/componentes/icone';
import { Carregando, Cartao, Tela } from '@/componentes/ui';
import { mesAtual } from '@/util/datas';
import { numeroDaFase, progressoDaFase, proximoPasso } from '@/util/fase';

export default function Inicio() {
  const qc = useQueryClient();
  const eu = useEu();
  const ia = useIA();
  const diagnostico = useDiagnostico();
  const conexoes = useConexoes();
  const [mes, setMes] = useState(mesAtual());
  const extrato = useExtrato(mes);
  const notificacoes = useNotificacoes();
  const plano = usePlano();
  const leitura = useLeitura();
  const [verLidas, setVerLidas] = useState(false);
  const [verIA, setVerIA] = useState(false);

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
  const p = plano.data;

  return (
    <Tela>
      <Saudacao nome={eu.data?.nome} naoLidas={naoLidas.length} onSino={() => setVerLidas((v) => !v)} />

      {mostrados.map((n) => {
        const visual = visualDoAviso(n.tipo);
        return <AvisoPendente key={n.id} titulo={n.titulo} texto={n.texto} tom={visual.tom} icone={visual.icone} onPress={() => abrirAviso(n)} />;
      })}

      {temBanco ? (
        <>
          <SaldoNaConta />
          <Cartao>
            <SeletorDeMes mes={mes} onChange={setMes} ate={mesAtual()} />
            {e ? <ResumoDoMes key={mes} extrato={e} mes={mes} /> : <Carregando />}
          </Cartao>
          <Dividas />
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

      {ia.ligada && diagnostico.data ? (
        <>
          <ItemAcao
            ia
            icone="sparkles-outline"
            tom="violeta"
            titulo="Inteligência artificial"
            texto={verIA ? 'Escolha o que quer ver' : 'Leitura do seu dinheiro, onde economizar e perguntas'}
            onPress={() => setVerIA((v) => !v)}
          />
          {verIA ? (
            <>
              <ItemAcao ia icone="document-text-outline" tom="violeta" titulo={leitura.data ? leitura.data.titulo : 'Leitura do seu diagnóstico'} texto="Sua situação em palavras simples" onPress={() => router.push('/leitura')} />
              {temBanco ? <ItemAcao ia icone="cut-outline" tom="violeta" titulo="Onde dá para economizar" texto="Sem mexer no essencial" onPress={() => router.push('/economias')} /> : null}
              <ItemAcao icone="bar-chart-outline" tom="violeta" titulo="Análises do mês" texto="O que mudou de um mês para o outro" onPress={() => router.push('/analises')} />
              <ItemAcao icone="chatbubbles-outline" tom="violeta" titulo="Pergunte à IA" texto="Tire dúvidas sobre o seu dinheiro" onPress={() => router.push('/perguntar')} />
            </>
          ) : null}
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
