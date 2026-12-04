import { useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { Modal, Pressable, ScrollView, Text, View } from 'react-native';

import { api, detalheDoProblema, errosDeValidacao, type CategoriaInfo } from '@/api/client';
import { chaves, recarregarDadosBancarios } from '@/api/consultas';
import { Icone, corSuave, type NomeIcone } from '@/componentes/icone';
import { Aviso, Botao, Campo, Texto } from '@/componentes/ui';
import { RAIO, useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';

/** Os ícones que dá para escolher (Ionicons; a API guarda como "io:<nome>"). */
const ICONES: NomeIcone[] = [
  'barbell-outline', 'bicycle-outline', 'paw-outline', 'gift-outline', 'airplane-outline', 'bus-outline',
  'car-outline', 'cafe-outline', 'beer-outline', 'pizza-outline', 'fast-food-outline', 'restaurant-outline',
  'shirt-outline', 'cut-outline', 'medkit-outline', 'school-outline', 'book-outline', 'game-controller-outline',
  'musical-notes-outline', 'film-outline', 'home-outline', 'construct-outline', 'heart-outline', 'sparkles-outline',
];

const CORES = ['#3355ff', '#06b6d4', '#8b5cf6', '#f59e0b', '#e05252', '#1d9e63', '#ec4899', '#f97316', '#84cc16', '#14b8a6', '#64748b', '#a16207'];

export type FolhaDeCategoria =
  /** Criar no grupo da seção onde o "+" foi tocado. */
  | { modo: 'nova'; grupoId: string; secao: string }
  /** Editar ou apagar uma criada pelo usuário. */
  | { modo: 'editar'; categoria: CategoriaInfo };

/**
 * Folha de baixo para criar (nome, ícone e cor) ou editar uma categoria do usuário. A categoria é só dele.
 * Ao apagar, as transações dela voltam para a classificação automática.
 */
export function FolhaNovaCategoria({
  folha,
  onFechar,
  onCriada,
}: {
  folha: FolhaDeCategoria | null;
  onFechar: () => void;
  /** Depois de criar: a tela usa a nova na transação. */
  onCriada?: (c: CategoriaInfo) => void;
}) {
  return (
    <Modal visible={!!folha} transparent animationType="fade" onRequestClose={onFechar}>
      {/* A chave recria o formulário a cada abertura, com os valores da categoria */}
      {folha ? <Formulario key={folha.modo === 'editar' ? folha.categoria.id : `nova-${folha.grupoId}`} folha={folha} onFechar={onFechar} onCriada={onCriada} /> : null}
    </Modal>
  );
}

function Formulario({ folha, onFechar, onCriada }: { folha: FolhaDeCategoria; onFechar: () => void; onCriada?: (c: CategoriaInfo) => void }) {
  const c = useCores();
  const qc = useQueryClient();
  const editando = folha.modo === 'editar' ? folha.categoria : null;
  const [nome, setNome] = useState(editando?.nome ?? '');
  const [icone, setIcone] = useState<string>(editando?.icone.startsWith('io:') ? editando.icone.slice(3) : ICONES[0]);
  const [cor, setCor] = useState(editando?.cor ?? CORES[0]);
  const [salvando, setSalvando] = useState(false);
  const [confirmarApagar, setConfirmarApagar] = useState(false);
  const [erros, setErros] = useState<Record<string, string[]>>({});
  const [erro, setErro] = useState<string | null>(null);

  const falhou = (corpo: unknown, status: number) => {
    const porCampo = errosDeValidacao(corpo);
    setErros(porCampo);
    setErro(Object.keys(porCampo).length > 0 ? null : (detalheDoProblema(corpo) ?? `Erro ${status}`));
  };

  const salvar = async () => {
    if (salvando) return;
    setSalvando(true);
    setErros({});
    setErro(null);
    const corpo = { nome: nome.trim(), icone: `io:${icone}`, cor };
    const { data, error, response } = editando
      ? await api.PUT('/api/categorias/{id}', { params: { path: { id: editando.id } }, body: corpo })
      : await api.POST('/api/categorias', { body: { ...corpo, grupoId: folha.modo === 'nova' ? folha.grupoId : '' } });
    setSalvando(false);
    if (!response.ok || !data) return falhou(error, response.status);
    await qc.invalidateQueries({ queryKey: chaves.categorias });
    onFechar();
    if (!editando) onCriada?.(data);
  };

  const apagar = async () => {
    if (salvando || !editando) return;
    setSalvando(true);
    setErro(null);
    const { error, response } = await api.DELETE('/api/categorias/{id}', { params: { path: { id: editando.id } } });
    setSalvando(false);
    if (!response.ok) return falhou(error, response.status);
    await qc.invalidateQueries({ queryKey: chaves.categorias });
    await recarregarDadosBancarios(qc);
    onFechar();
  };

  return (
    <View style={{ flex: 1, justifyContent: 'flex-end' }}>
      <Pressable accessibilityLabel="Fechar" onPress={onFechar} style={{ position: 'absolute', top: 0, right: 0, bottom: 0, left: 0, backgroundColor: 'rgba(0, 0, 0, 0.45)' }} />
      <View
        style={{
          maxHeight: '88%',
          width: '100%',
          maxWidth: 560,
          alignSelf: 'center',
          backgroundColor: c.fundo,
          borderTopLeftRadius: RAIO + 6,
          borderTopRightRadius: RAIO + 6,
          borderWidth: 1,
          borderColor: c.borda,
        }}>
        <ScrollView contentContainerStyle={{ padding: 20, gap: 14 }} keyboardShouldPersistTaps="handled">
          <View style={{ flexDirection: 'row', alignItems: 'center', gap: 12 }}>
            <View style={{ width: 42, height: 42, borderRadius: 12, backgroundColor: corSuave(cor), alignItems: 'center', justifyContent: 'center' }}>
              <Icone nome={icone as NomeIcone} cor={cor} tamanho={20} />
            </View>
            <View style={{ flex: 1, gap: 2 }}>
              <Text style={[fonte('700'), { color: c.texto, fontSize: 17 }]}>{editando ? 'Editar categoria' : 'Nova categoria'}</Text>
              <Text style={[fonte(), { color: c.apagado, fontSize: 13 }]}>{editando ? 'Criada por você' : `Em ${folha.modo === 'nova' ? folha.secao : ''}`}</Text>
            </View>
          </View>

          <Campo
            rotulo="Nome"
            value={nome}
            onChangeText={setNome}
            placeholder="Ex.: Academia"
            maxLength={40}
            autoFocus={!editando}
            returnKeyType="done"
            onSubmitEditing={salvar}
            erro={erros.nome?.[0]}
          />

          <View style={{ gap: 8 }}>
            <Text style={[fonte('600'), { color: c.texto2, fontSize: 13 }]}>Ícone</Text>
            <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 8 }}>
              {ICONES.map((i) => {
                const marcado = i === icone;
                return (
                  <Pressable
                    key={i}
                    accessibilityRole="radio"
                    accessibilityState={{ checked: marcado }}
                    accessibilityLabel={i.replace('-outline', '').replace(/-/g, ' ')}
                    onPress={() => setIcone(i)}
                    style={{
                      width: 44,
                      height: 44,
                      borderRadius: 12,
                      alignItems: 'center',
                      justifyContent: 'center',
                      borderWidth: marcado ? 2 : 1,
                      borderColor: marcado ? cor : c.borda,
                      backgroundColor: marcado ? corSuave(cor) : c.cartao,
                    }}>
                    <Icone nome={i} cor={marcado ? cor : c.texto2} tamanho={20} />
                  </Pressable>
                );
              })}
            </View>
            {erros.icone?.[0] ? <Text style={[fonte(), { color: c.vermelho, fontSize: 13 }]}>{erros.icone[0]}</Text> : null}
          </View>

          <View style={{ gap: 8 }}>
            <Text style={[fonte('600'), { color: c.texto2, fontSize: 13 }]}>Cor</Text>
            <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 10 }}>
              {CORES.map((x) => {
                const marcado = x === cor;
                return (
                  <Pressable
                    key={x}
                    accessibilityRole="radio"
                    accessibilityState={{ checked: marcado }}
                    accessibilityLabel={`Cor ${x}`}
                    onPress={() => setCor(x)}
                    style={{ width: 34, height: 34, borderRadius: 17, backgroundColor: x, alignItems: 'center', justifyContent: 'center', borderWidth: marcado ? 3 : 0, borderColor: c.texto }}>
                    {marcado ? <Icone nome="checkmark" cor="#fff" tamanho={16} /> : null}
                  </Pressable>
                );
              })}
            </View>
          </View>

          {erros.grupoId?.[0] ? <Aviso>{erros.grupoId[0]}</Aviso> : null}
          {erro ? <Aviso>{erro}</Aviso> : null}

          <Botao titulo={editando ? 'Salvar' : 'Criar e usar nesta transação'} onPress={salvar} carregando={salvando} desativado={nome.trim().length < 2} />

          {editando ? (
            confirmarApagar ? (
              <View style={{ gap: 8 }}>
                <Texto fraco>As transações desta categoria e as regras que apontam para ela voltam para a classificação automática.</Texto>
                <View style={{ flexDirection: 'row', gap: 10 }}>
                  <View style={{ flex: 1 }}>
                    <Botao titulo="Cancelar" tipo="secundario" onPress={() => setConfirmarApagar(false)} />
                  </View>
                  <View style={{ flex: 1 }}>
                    <Botao titulo="Apagar" onPress={apagar} carregando={salvando} />
                  </View>
                </View>
              </View>
            ) : (
              <Pressable accessibilityRole="button" onPress={() => setConfirmarApagar(true)} style={{ alignSelf: 'center', padding: 8 }}>
                <Text style={[fonte('600'), { color: c.vermelho, fontSize: 14 }]}>Apagar categoria</Text>
              </Pressable>
            )
          ) : (
            <Botao titulo="Cancelar" tipo="secundario" onPress={onFechar} />
          )}
        </ScrollView>
      </View>
    </View>
  );
}
