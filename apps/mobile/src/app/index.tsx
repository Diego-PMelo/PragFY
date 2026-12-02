import { Redirect } from 'expo-router';

import { API_URL } from '@/api/client';
import { useConfig, useDiagnostico } from '@/api/consultas';
import { Aviso, Botao, Carregando, Tela, Titulo } from '@/componentes/ui';
import { useSessao } from '@/sessao/sessao';

/** Porta de entrada: decide para onde ir conforme a edição, a sessão e o diagnóstico. */
export default function Entrada() {
  const { tokens, carregada } = useSessao();
  const config = useConfig();
  const diagnostico = useDiagnostico();

  if (!carregada || config.isPending) return <Carregando />;

  if (config.isError) {
    return (
      <Tela>
        <Titulo sub="Não foi possível falar com o servidor do PragFy.">Sem conexão</Titulo>
        <Aviso>
          {API_URL} · {config.error.message}
        </Aviso>
        <Botao titulo="Tentar de novo" onPress={() => config.refetch()} />
      </Tela>
    );
  }

  if (!tokens) return <Redirect href={config.data.precisaCriarConta ? '/criar-conta' : '/login'} />;

  if (diagnostico.isPending) return <Carregando />;
  if (diagnostico.isError) return <Redirect href="/login" />;

  return <Redirect href={diagnostico.data ? '/inicio' : '/onboarding'} />;
}
