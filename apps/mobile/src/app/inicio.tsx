import { useQueryClient } from '@tanstack/react-query';
import { router, type Href } from 'expo-router';
import { Pressable, Text, View } from 'react-native';

import { api } from '@/api/client';
import { chaves, useConexoes, useConfig, useDiagnostico, useEu, useExtrato, useLeitura, useNotificacoes, useOpcoesDiagnostico, usePlano } from '@/api/consultas';
import { Botao, Carregando, Cartao, Tela, Texto, Titulo } from '@/componentes/ui';
import { removerDispositivo, usePush } from '@/notificacoes/push';
import { useSessao } from '@/sessao/sessao';
import { useCores } from '@/tema/cores';
import { mesAtual, nomeDoMes } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

export default function Inicio() {
  const cores = useCores();
  const qc = useQueryClient();
  const sair = useSessao((s) => s.sair);
  const eu = useEu();
  const config = useConfig();
  const diagnostico = useDiagnostico();
  const opcoes = useOpcoesDiagnostico();
  const conexoes = useConexoes();
  const mes = mesAtual();
  const extrato = useExtrato(mes);
  const notificacoes = useNotificacoes();
  const plano = usePlano();
  const leitura = useLeitura();
  usePush();

  if (eu.isPending || diagnostico.isPending || conexoes.isPending) return <Carregando />;

  const d = diagnostico.data;
  const temBanco = (conexoes.data?.length ?? 0) > 0;
  const naoLidas = notificacoes.data?.filter((n) => !n.lida) ?? [];
  const rotuloObjetivo = (id: string) => opcoes.data?.objetivos.find((o) => o.id === id)?.rotulo ?? id;

  const abrirAviso = async (id: string, link: string | null | undefined) => {
    await api.POST('/api/notificacoes/{id}/lida', { params: { path: { id } } });
    await qc.invalidateQueries({ queryKey: chaves.notificacoes });
    if (link) router.push(link as Href);
  };

  return (
    <Tela
      rodape={
        <>
          <Botao
            titulo="Sair"
            tipo="secundario"
            onPress={async () => {
              await removerDispositivo();
              await sair();
              router.replace('/');
            }}
          />
          <Botao titulo="Apagar minha conta" tipo="secundario" onPress={() => router.push('/apagar-conta')} />
        </>
      }>
      <View style={{ flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center', marginTop: 8 }}>
        <Text style={{ fontSize: 26, fontWeight: '800', color: cores.texto }}>
          Prag<Text style={{ color: cores.destaque }}>Fy</Text>
        </Text>
        {config.data ? (
          <Text style={{ fontSize: 12, fontWeight: '700', color: cores.texto2, textTransform: 'uppercase' }}>Edição {config.data.edicao}</Text>
        ) : null}
      </View>

      <Titulo>Olá{eu.data?.nome ? `, ${eu.data.nome}` : ''}!</Titulo>

      {naoLidas.map((n) => (
        <Pressable key={n.id} accessibilityRole="button" onPress={() => abrirAviso(n.id, n.link)}>
          <Cartao cor={n.tipo === 'a-classificar' ? cores.ambar : n.tipo === 'analise-mensal' ? cores.destaque : cores.vermelho}>
            <Text style={{ color: cores.texto, fontWeight: '700', fontSize: 15 }}>{n.titulo}</Text>
            <Texto fraco>{n.texto}</Texto>
          </Cartao>
        </Pressable>
      ))}

      {plano.data ? (
        <Pressable accessibilityRole="button" onPress={() => router.push('/plano')}>
          <Cartao cor={plano.data.fase === 'SairDoVermelho' ? cores.vermelho : plano.data.fase === 'CriarUmColchao' ? cores.ambar : cores.verde}>
            <Texto fraco>
              {plano.data.fase === 'SairDoVermelho'
                ? 'Fase 1 de 3 · Sair do vermelho'
                : plano.data.fase === 'CriarUmColchao'
                  ? 'Fase 2 de 3 · Criar um colchão'
                  : 'Fase 3 de 3 · Fazer o dinheiro crescer'}
            </Texto>
            <Text style={{ color: cores.texto, fontWeight: '700', fontSize: 16 }}>
              {plano.data.dividas
                ? plano.data.dividas.meses
                  ? `Livre das dívidas em ~${plano.data.dividas.meses} meses`
                  : 'Monte seu plano para sair das dívidas'
                : plano.data.carteira
                  ? `Investir ${formatarReais(plano.data.carteira.aporteCarteira)} por mês`
                  : `Guardar ${formatarReais(plano.data.reserva?.guardarPorMes)} por mês`}
            </Text>
            <Text style={{ color: cores.destaque, fontWeight: '700' }}>Ver meu plano ›</Text>
          </Cartao>
        </Pressable>
      ) : null}

      {temBanco && extrato.data ? (
        <Cartao>
          <Texto fraco>{nomeDoMes(mes)}</Texto>
          <Linha rotulo="Entrou" valor={formatarReais(extrato.data.entradas)} cor={cores.verde} />
          <Linha rotulo="Saiu" valor={formatarReais(extrato.data.saidas)} cor={cores.vermelho} />
          <Linha
            rotulo={Number(extrato.data.resultado) >= 0 ? 'Sobrou' : 'Faltou'}
            valor={formatarReais(Math.abs(Number(extrato.data.resultado)))}
            cor={Number(extrato.data.resultado) >= 0 ? cores.verde : cores.vermelho}
          />
          <Botao titulo="Ver gastos do mês" tipo="secundario" onPress={() => router.push('/gastos')} />
          {Number(extrato.data.pendentes) > 0 ? (
            <Botao titulo={`${extrato.data.pendentes} para classificar`} onPress={() => router.push('/classificar')} />
          ) : null}
        </Cartao>
      ) : (
        <Cartao cor={cores.destaque}>
          <Texto>Conecte seus bancos</Texto>
          <Texto fraco>Pelo Meu Pluggy, seus gastos e receitas entram sozinhos, já categorizados.</Texto>
          <Botao titulo="Conectar um banco" onPress={() => router.push('/conexoes')} />
        </Cartao>
      )}

      {d ? (
        <Cartao>
          <Texto fraco>✦ Inteligência artificial</Texto>
          {leitura.data ? (
            <Pressable accessibilityRole="button" onPress={() => router.push('/leitura')}>
              <Text style={{ color: cores.texto, fontWeight: '700', fontSize: 15 }}>{leitura.data.titulo}</Text>
              <Texto fraco>Primeiro passo: {leitura.data.primeiroPasso}</Texto>
            </Pressable>
          ) : (
            <Botao titulo="Leitura do diagnóstico" tipo="secundario" onPress={() => router.push('/leitura')} />
          )}
          {temBanco ? <Botao titulo="Onde dá para economizar" tipo="secundario" onPress={() => router.push('/economias')} /> : null}
          <Botao titulo="Análises mensais" tipo="secundario" onPress={() => router.push('/analises')} />
          <Botao titulo="Pergunte à IA" tipo="secundario" onPress={() => router.push('/perguntar')} />
        </Cartao>
      ) : null}

      {d ? (
        <Cartao>
          <Texto fraco>Seu diagnóstico</Texto>
          <Linha rotulo="Renda informada" valor={formatarReais(d.rendaMensal)} />
          <Linha rotulo="Custo de vida informado" valor={formatarReais(d.custoDeVidaMensal)} />
          <Linha rotulo="Objetivos" valor={d.objetivos.map(rotuloObjetivo).join(', ')} />
          <Botao titulo="Refazer o diagnóstico" tipo="secundario" onPress={() => router.push('/diagnostico')} />
        </Cartao>
      ) : null}

      {temBanco ? <Botao titulo="Bancos conectados" tipo="secundario" onPress={() => router.push('/conexoes')} /> : null}
    </Tela>
  );
}

function Linha({ rotulo, valor, cor }: { rotulo: string; valor: string; cor?: string }) {
  const cores = useCores();
  return (
    <View style={{ flexDirection: 'row', justifyContent: 'space-between', gap: 12 }}>
      <Text style={{ color: cores.texto2, fontSize: 14 }}>{rotulo}</Text>
      <Text style={{ color: cor ?? cores.texto, fontSize: 14, fontWeight: '600', flexShrink: 1, textAlign: 'right' }}>{valor}</Text>
    </View>
  );
}
