import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useState } from 'react';
import { Text } from 'react-native';

import { api, detalheDoProblema } from '@/api/client';
import { useAnalises, useConfig } from '@/api/consultas';
import { AvisoIaDesligada, SeloIA } from '@/componentes/ia';
import { Aviso, Botao, Carregando, Cartao, Tela, Texto, Titulo } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { nomeDoMes } from '@/util/datas';

/** Análises mensais: todo dia 1 a IA relê o mês que passou e o que mudou no plano. */
export default function Analises() {
  const cores = useCores();
  const qc = useQueryClient();
  const config = useConfig();
  const analises = useAnalises();
  const [gerando, setGerando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);

  if (analises.isPending) return <Carregando />;

  const gerar = async () => {
    setErro(null);
    setGerando(true);
    const { error, response } = await api.POST('/api/analises/gerar', { body: { mes: null } });
    setGerando(false);
    if (!response.ok) setErro(detalheDoProblema(error) ?? `Não foi possível gerar (${response.status}).`);
    await qc.invalidateQueries({ queryKey: ['analises'] });
  };

  return (
    <Tela
      rodape={
        <>
          {config.data?.iaConfigurada ? <Botao titulo="Analisar o mês passado agora" tipo="secundario" carregando={gerando} onPress={gerar} /> : null}
          <Botao titulo="Voltar" tipo="secundario" onPress={() => router.back()} />
        </>
      }>
      <SeloIA />
      <Titulo sub="Todo dia 1, a IA relê o mês que passou, registra o que mudou e o que vale acompanhar.">Análises mensais</Titulo>
      <AvisoIaDesligada />
      {erro ? <Aviso>{erro}</Aviso> : null}
      {analises.data?.length === 0 && !gerando ? <Texto fraco>Nenhuma análise ainda. A primeira chega no próximo dia 1.</Texto> : null}

      {analises.data?.map((a, i) => (
        <Cartao key={a.id} cor={i === 0 ? cores.destaque : undefined}>
          <Texto fraco>{nomeDoMes(a.mes)}</Texto>
          <Text style={{ color: cores.texto, fontWeight: '800', fontSize: 16 }}>{a.titulo}</Text>
          <Texto>{a.texto}</Texto>
          {a.mudancas.map((m) => (
            <Texto key={m} fraco>• {m}</Texto>
          ))}
          <Texto fraco>Próximo mês: {a.proximoMes}</Texto>
        </Cartao>
      ))}
    </Tela>
  );
}
