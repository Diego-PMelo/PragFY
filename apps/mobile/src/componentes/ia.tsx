import { Text, View } from 'react-native';

import { useConfig } from '@/api/consultas';
import { Aviso } from '@/componentes/ui';
import { useCores } from '@/tema/cores';

/** Selo "IA" para o que a IA escreveu. */
export function SeloIA({ texto = 'IA' }: { texto?: string }) {
  const cores = useCores();
  return (
    <View style={{ alignSelf: 'flex-start', backgroundColor: cores.elevado, borderRadius: 999, paddingHorizontal: 10, paddingVertical: 3 }}>
      <Text style={{ color: cores.destaque, fontWeight: '800', fontSize: 12 }}>✦ {texto}</Text>
    </View>
  );
}

/** Mostra como configurar a chave quando a IA ainda não está ligada. Devolve null se estiver. */
export function AvisoIaDesligada() {
  const config = useConfig();
  if (!config.data || config.data.iaConfigurada) return null;
  return (
    <Aviso>
      A IA ainda não está ligada na API. No computador, na pasta do PragFy, rode:{'\n\n'}
      {'dotnet user-secrets set Anthropic:ApiKey "SUA_CHAVE" --project src/PragFy.Api\n\n'}
      Depois reinicie a API. A chave é criada no Console da Anthropic.
    </Aviso>
  );
}
