import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useState } from 'react';
import { Text, View } from 'react-native';

import { api, detalheDoProblema, errosDeValidacao, type Conexao } from '@/api/client';
import { recarregarDadosBancarios, useConexoes, useCredenciaisMeuPluggy } from '@/api/consultas';
import { Cabecalho } from '@/componentes/blocos';
import { Aviso, Botao, Campo, Carregando, Cartao, Tela, Texto } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { confirmar } from '@/util/confirmar';
import { dataHora } from '@/util/datas';
import { contagem } from '@/util/texto';

/** Edição Pessoal: os bancos são conectados no Meu Pluggy e o app só cadastra o itemId. */
export default function Conexoes() {
  const cores = useCores();
  const credenciais = useCredenciaisMeuPluggy();
  const conexoes = useConexoes();
  const qc = useQueryClient();
  const [itemId, setItemId] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState<string | null>(null);

  if (credenciais.isPending || conexoes.isPending) return <Carregando />;
  const comCredenciais = !!credenciais.data?.configuradas;

  const conectar = async () => {
    setErro(null);
    setAviso(null);
    setOcupado('novo');
    const { data, error, response } = await api.POST('/api/conexoes', { body: { itemId: itemId.trim() } });
    setOcupado(null);
    if (!response.ok || !data) {
      const campos = Object.values(errosDeValidacao(error)).flat();
      setErro(campos[0] ?? detalheDoProblema(error) ?? `Não foi possível conectar (${response.status}).`);
      return;
    }
    setItemId('');
    setAviso(`${data.conexao.banco} conectado: ${data.transacoesNovas} transações, ${data.pendentes} para classificar.`);
    await recarregarDadosBancarios(qc);
  };

  const sincronizar = async (c: Conexao) => {
    setErro(null);
    setAviso(null);
    setOcupado(c.id);
    const { data, error, response } = await api.POST('/api/conexoes/{id}/sincronizar', { params: { path: { id: c.id } } });
    setOcupado(null);
    if (!response.ok || !data) {
      setErro(detalheDoProblema(error) ?? `Não foi possível sincronizar (${response.status}).`);
    } else {
      setAviso(`${c.banco}: ${data.transacoesNovas} transações novas.`);
    }
    await recarregarDadosBancarios(qc);
  };

  const remover = async (c: Conexao) => {
    const ok = await confirmar(`Remover ${c.banco}?`, 'As contas, transações e dívidas que vieram deste banco serão apagadas do PragFy.', 'Remover');
    if (!ok) return;
    await api.DELETE('/api/conexoes/{id}', { params: { path: { id: c.id } } });
    await recarregarDadosBancarios(qc);
  };

  return (
    <Tela>
      <Cabecalho voltar titulo="Bancos conectados" sub="Seus bancos entram pelo Meu Pluggy, o app gratuito da Pluggy para uso pessoal." />

      <Cartao>
        <Text style={{ ...fonte(), fontSize: 16, ...fonte('700'), color: cores.texto }}>Seu Meu Pluggy</Text>
        {comCredenciais ? (
          <Texto fraco>
            {credenciais.data?.origem === 'servidor'
              ? `Usando as credenciais do servidor (Client ID …${credenciais.data.clientIdFinal}).`
              : `Client ID …${credenciais.data?.clientIdFinal}. O secret fica criptografado no servidor.`}
          </Texto>
        ) : (
          <Aviso>Cadastre o Client ID e o Client Secret do seu Meu Pluggy para conectar os seus bancos.</Aviso>
        )}
        <Botao
          titulo={comCredenciais ? 'Trocar credenciais' : 'Cadastrar credenciais'}
          tipo={comCredenciais ? 'secundario' : 'principal'}
          onPress={() => router.push('/meu-pluggy')}
        />
      </Cartao>

      {conexoes.data?.length === 0 ? <Texto fraco>Nenhum banco conectado ainda.</Texto> : null}
      {conexoes.data?.map((c) => (
        <Cartao key={c.id} cor={c.corBanco ? `#${c.corBanco.replace('#', '')}` : cores.destaque}>
          <Text style={{ ...fonte(), fontSize: 17, ...fonte('700'), color: cores.texto }}>{c.banco}</Text>
          <Texto fraco>
            {contagem(Number(c.contas), 'conta', 'contas')} · sincronizado {dataHora(c.sincronizadoEm)}
          </Texto>
          {c.autorizacaoExpiraEm ? (
            <Text style={{ ...fonte(), color: c.autorizacaoVencendo ? cores.ambar : cores.texto2, fontSize: 14 }}>
              Autorização até {new Date(c.autorizacaoExpiraEm).toLocaleDateString('pt-BR')}
              {c.autorizacaoVencendo ? ' · renove no Dashboard da Pluggy' : ''}
            </Text>
          ) : null}
          {c.erro ? <Text style={{ ...fonte(), color: cores.vermelho, fontSize: 14 }}>{c.erro}</Text> : null}
          <View style={{ flexDirection: 'row', gap: 10, marginTop: 6 }}>
            <View style={{ flex: 1 }}>
              <Botao titulo="Sincronizar agora" tipo="secundario" carregando={ocupado === c.id} onPress={() => sincronizar(c)} />
            </View>
            <View style={{ flex: 1 }}>
              <Botao titulo="Remover" tipo="secundario" onPress={() => remover(c)} />
            </View>
          </View>
        </Cartao>
      ))}

      {aviso ? <Aviso tipo="info">{aviso}</Aviso> : null}
      {erro ? <Aviso>{erro}</Aviso> : null}

      <Cartao>
        <Text style={{ ...fonte(), fontSize: 16, ...fonte('700'), color: cores.texto }}>Conectar um banco</Text>
        <Texto fraco>
          1. No meu.pluggy.ai, conecte o banco pelo Open Finance.{'\n'}
          2. No Dashboard da Pluggy, na página Demo da sua aplicação, clique em &quot;Connect Account&quot; → MeuPluggy.{'\n'}
          3. Em &quot;Connected Items&quot;, copie o Item ID do banco e cole aqui.
        </Texto>
        <Campo
          rotulo="Item ID"
          placeholder="1a2b3c4d-..."
          autoCapitalize="none"
          autoCorrect={false}
          value={itemId}
          onChangeText={setItemId}
        />
        <Botao
          titulo="Conectar"
          onPress={conectar}
          carregando={ocupado === 'novo'}
          desativado={!itemId.trim() || !comCredenciais}
        />
        <Texto fraco>A primeira sincronização traz até 12 meses de transações. Depois, o PragFy busca o que há de novo toda vez que você abre o app (e todo dia às 7h). O Meu Pluggy atualiza cada banco a cada 24 horas: o que acabou de acontecer pode levar até um dia para aparecer.</Texto>
      </Cartao>
    </Tela>
  );
}
