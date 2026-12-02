import { router } from 'expo-router';
import { Text, View } from 'react-native';

import { useConfig, useDiagnostico, useEu, useOpcoesDiagnostico } from '@/api/consultas';
import { Botao, Carregando, Cartao, Tela, Texto, Titulo } from '@/componentes/ui';
import { useSessao } from '@/sessao/sessao';
import { useCores } from '@/tema/cores';
import { formatarReais } from '@/util/dinheiro';

export default function Inicio() {
  const cores = useCores();
  const sair = useSessao((s) => s.sair);
  const eu = useEu();
  const config = useConfig();
  const diagnostico = useDiagnostico();
  const opcoes = useOpcoesDiagnostico();

  if (eu.isPending || diagnostico.isPending) return <Carregando />;

  const d = diagnostico.data;
  const rotuloObjetivo = (id: string) => opcoes.data?.objetivos.find((o) => o.id === id)?.rotulo ?? id;

  return (
    <Tela
      rodape={
        <>
          <Botao titulo="Refazer o diagnóstico" tipo="secundario" onPress={() => router.push('/diagnostico')} />
          <Botao
            titulo="Sair"
            tipo="secundario"
            onPress={async () => {
              await sair();
              router.replace('/');
            }}
          />
        </>
      }>
      <View style={{ flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center', marginTop: 8 }}>
        <Text style={{ fontSize: 26, fontWeight: '800', color: cores.texto }}>
          Prag<Text style={{ color: cores.destaque }}>Fy</Text>
        </Text>
        {config.data ? (
          <Text style={{ fontSize: 12, fontWeight: '700', color: cores.texto2, textTransform: 'uppercase' }}>
            Edição {config.data.edicao}
          </Text>
        ) : null}
      </View>

      <Titulo sub="Seu diagnóstico está salvo.">Olá{eu.data?.nome ? `, ${eu.data.nome}` : ''}!</Titulo>

      {d ? (
        <Cartao>
          <Texto fraco>O que você informou</Texto>
          <Linha rotulo="Renda mensal" valor={formatarReais(d.rendaMensal)} />
          <Linha rotulo="Custo de vida" valor={formatarReais(d.custoDeVidaMensal)} />
          <Linha rotulo="Guardado" valor={formatarReais(d.reservaAtual)} />
          <Linha rotulo="Objetivos" valor={d.objetivos.map(rotuloObjetivo).join(', ')} />
        </Cartao>
      ) : null}

      <Cartao cor={cores.ambar}>
        <Texto>Próximos passos</Texto>
        <Texto fraco>
          Conectar seus bancos pelo Meu Pluggy, para os gastos entrarem sozinhos, e montar o plano da sua fase com a ajuda da IA.
        </Texto>
      </Cartao>
    </Tela>
  );
}

function Linha({ rotulo, valor }: { rotulo: string; valor: string }) {
  const cores = useCores();
  return (
    <View style={{ flexDirection: 'row', justifyContent: 'space-between', gap: 12 }}>
      <Text style={{ color: cores.texto2, fontSize: 14 }}>{rotulo}</Text>
      <Text style={{ color: cores.texto, fontSize: 14, fontWeight: '600', flexShrink: 1, textAlign: 'right' }}>{valor}</Text>
    </View>
  );
}
