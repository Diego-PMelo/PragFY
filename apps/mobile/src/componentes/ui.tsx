import type { ReactNode } from 'react';
import {
  ActivityIndicator,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
  type TextInputProps,
} from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { useCores, type Paleta } from '@/tema/cores';

/** Tela com rolagem, margens e largura máxima (para a versão web). */
export function Tela({ children, rodape }: { children: ReactNode; rodape?: ReactNode }) {
  const s = estilos(useCores());
  return (
    <SafeAreaView style={s.tela}>
      <ScrollView contentContainerStyle={s.conteudo} keyboardShouldPersistTaps="handled">
        {children}
      </ScrollView>
      {rodape ? <View style={s.rodape}>{rodape}</View> : null}
    </SafeAreaView>
  );
}

export function Carregando({ texto }: { texto?: string }) {
  const cores = useCores();
  const s = estilos(cores);
  return (
    <SafeAreaView style={[s.tela, s.centro]}>
      <ActivityIndicator color={cores.destaque} size="large" />
      {texto ? <Text style={[s.texto2, { marginTop: 12 }]}>{texto}</Text> : null}
    </SafeAreaView>
  );
}

export function Titulo({ children, sub }: { children: ReactNode; sub?: ReactNode }) {
  const s = estilos(useCores());
  return (
    <View style={{ gap: 6, marginBottom: 8 }}>
      <Text style={s.titulo}>{children}</Text>
      {sub ? <Text style={s.texto2}>{sub}</Text> : null}
    </View>
  );
}

export function Cartao({ children, cor }: { children: ReactNode; cor?: string }) {
  const s = estilos(useCores());
  return <View style={[s.cartao, cor ? { borderLeftColor: cor, borderLeftWidth: 4 } : null]}>{children}</View>;
}

export function Texto({ children, fraco }: { children: ReactNode; fraco?: boolean }) {
  const s = estilos(useCores());
  return <Text style={fraco ? s.texto2 : s.texto}>{children}</Text>;
}

export function Botao({
  titulo,
  onPress,
  tipo = 'principal',
  carregando,
  desativado,
}: {
  titulo: string;
  onPress: () => void;
  tipo?: 'principal' | 'secundario';
  carregando?: boolean;
  desativado?: boolean;
}) {
  const cores = useCores();
  const s = estilos(cores);
  const inativo = desativado || carregando;
  return (
    <Pressable
      accessibilityRole="button"
      onPress={onPress}
      disabled={inativo}
      style={({ pressed }) => [
        s.botao,
        tipo === 'secundario' ? s.botaoSecundario : null,
        inativo ? { opacity: 0.5 } : null,
        pressed ? { opacity: 0.8 } : null,
      ]}>
      {carregando ? (
        <ActivityIndicator color={tipo === 'principal' ? '#fff' : cores.destaque} />
      ) : (
        <Text style={[s.botaoTexto, tipo === 'secundario' ? { color: cores.texto } : null]}>{titulo}</Text>
      )}
    </Pressable>
  );
}

export function Campo({ rotulo, erro, ...props }: TextInputProps & { rotulo: string; erro?: string }) {
  const cores = useCores();
  const s = estilos(cores);
  return (
    <View style={{ gap: 6 }}>
      <Text style={s.rotulo}>{rotulo}</Text>
      <TextInput
        placeholderTextColor={cores.apagado}
        {...props}
        style={[s.input, props.multiline ? { minHeight: 140, textAlignVertical: 'top' } : null, erro ? { borderColor: cores.vermelho } : null]}
      />
      {erro ? <Text style={s.erro}>{erro}</Text> : null}
    </View>
  );
}

export function Pergunta({ children }: { children: ReactNode }) {
  const s = estilos(useCores());
  return <Text style={[s.rotulo, { marginTop: 10 }]}>{children}</Text>;
}

type OpcaoUi = { id: string; rotulo: string; detalhe?: string | null };

/** Chips de escolha única ou múltipla. */
export function Chips({
  opcoes,
  valor,
  onChange,
}: {
  opcoes: OpcaoUi[];
  valor: string | string[];
  onChange: (v: string) => void;
}) {
  const cores = useCores();
  const s = estilos(cores);
  const marcado = (id: string) => (Array.isArray(valor) ? valor.includes(id) : valor === id);
  return (
    <View style={s.chips}>
      {opcoes.map((o) => (
        <Pressable
          key={o.id}
          accessibilityRole="button"
          accessibilityState={{ selected: marcado(o.id) }}
          onPress={() => onChange(o.id)}
          style={[s.chip, marcado(o.id) ? s.chipMarcado : null]}>
          <Text style={[s.chipTexto, marcado(o.id) ? { color: '#fff' } : null]}>{o.rotulo}</Text>
          {o.detalhe ? <Text style={[s.chipDetalhe, marcado(o.id) ? { color: '#dfe3ff' } : null]}>{o.detalhe}</Text> : null}
        </Pressable>
      ))}
    </View>
  );
}

/** Lista de opções em linhas, com detalhe abaixo do rótulo. */
export function ListaOpcoes({ opcoes, valor, onChange }: { opcoes: OpcaoUi[]; valor: string; onChange: (v: string) => void }) {
  const cores = useCores();
  const s = estilos(cores);
  return (
    <View style={{ gap: 8 }}>
      {opcoes.map((o) => (
        <Pressable
          key={o.id}
          accessibilityRole="radio"
          accessibilityState={{ checked: valor === o.id }}
          onPress={() => onChange(o.id)}
          style={[s.linhaOpcao, valor === o.id ? { borderColor: cores.destaque, backgroundColor: cores.elevado } : null]}>
          <View style={[s.radio, valor === o.id ? { borderColor: cores.destaque, backgroundColor: cores.destaque } : null]} />
          <View style={{ flex: 1, gap: 2 }}>
            <Text style={s.texto}>{o.rotulo}</Text>
            {o.detalhe ? <Text style={s.texto2}>{o.detalhe}</Text> : null}
          </View>
        </Pressable>
      ))}
    </View>
  );
}

export function Aviso({ children, tipo = 'erro' }: { children: ReactNode; tipo?: 'erro' | 'info' }) {
  const cores = useCores();
  const s = estilos(cores);
  return (
    <View style={[s.aviso, { borderColor: tipo === 'erro' ? cores.vermelho : cores.destaque }]}>
      <Text style={s.texto}>{children}</Text>
    </View>
  );
}

export function Progresso({ atual, total }: { atual: number; total: number }) {
  const cores = useCores();
  const s = estilos(cores);
  return (
    <View style={{ flexDirection: 'row', alignItems: 'center', gap: 10, marginBottom: 6 }}>
      <View style={s.barra}>
        <View style={[s.barraCheia, { width: `${(atual / total) * 100}%` }]} />
      </View>
      <Text style={s.texto2}>
        {atual}/{total}
      </Text>
    </View>
  );
}

const estilos = (c: Paleta) =>
  StyleSheet.create({
    tela: { flex: 1, backgroundColor: c.fundo },
    centro: { alignItems: 'center', justifyContent: 'center' },
    conteudo: { padding: 16, gap: 12, maxWidth: 560, width: '100%', alignSelf: 'center', flexGrow: 1 },
    rodape: { padding: 16, gap: 10, maxWidth: 560, width: '100%', alignSelf: 'center' },
    titulo: { fontSize: 24, fontWeight: '800', color: c.texto },
    texto: { fontSize: 15, color: c.texto, lineHeight: 21 },
    texto2: { fontSize: 14, color: c.texto2, lineHeight: 20 },
    rotulo: { fontSize: 13, fontWeight: '700', color: c.texto2 },
    erro: { fontSize: 13, color: c.vermelho },
    cartao: { backgroundColor: c.cartao, borderRadius: 18, padding: 16, gap: 8, borderWidth: 1, borderColor: c.borda },
    input: {
      backgroundColor: c.cartao,
      borderWidth: 1,
      borderColor: c.borda,
      borderRadius: 12,
      paddingHorizontal: 14,
      paddingVertical: 12,
      fontSize: 16,
      color: c.texto,
    },
    botao: { backgroundColor: c.destaque, paddingVertical: 14, borderRadius: 14, alignItems: 'center' },
    botaoSecundario: { backgroundColor: 'transparent', borderWidth: 1, borderColor: c.borda },
    botaoTexto: { color: '#fff', fontWeight: '700', fontSize: 16 },
    chips: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
    chip: { paddingVertical: 9, paddingHorizontal: 14, borderRadius: 999, borderWidth: 1, borderColor: c.borda, backgroundColor: c.cartao },
    chipMarcado: { backgroundColor: c.destaque, borderColor: c.destaque },
    chipTexto: { fontSize: 14, color: c.texto, fontWeight: '600' },
    chipDetalhe: { fontSize: 12, color: c.apagado },
    linhaOpcao: {
      flexDirection: 'row',
      alignItems: 'center',
      gap: 12,
      padding: 14,
      borderRadius: 14,
      borderWidth: 1,
      borderColor: c.borda,
      backgroundColor: c.cartao,
    },
    radio: { width: 18, height: 18, borderRadius: 9, borderWidth: 2, borderColor: c.apagado },
    aviso: { borderWidth: 1, borderRadius: 12, padding: 12, backgroundColor: c.cartao },
    barra: { flex: 1, height: 6, borderRadius: 3, backgroundColor: c.elevado, overflow: 'hidden' },
    barraCheia: { height: 6, borderRadius: 3, backgroundColor: c.destaque },
  });
