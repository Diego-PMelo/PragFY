namespace PragFy.Domain.Usuarios;

/// <summary>CPF: só os 11 dígitos, com os dois dígitos verificadores conferidos.</summary>
public static class Cpf
{
    /// <summary>Os 11 dígitos do CPF (aceita pontos, traço e espaços), ou nulo se não for um CPF válido.</summary>
    public static string? Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        var digitos = new string(texto.Where(char.IsAsciiDigit).ToArray());
        if (digitos.Length != 11 || texto.Any(c => !char.IsAsciiDigit(c) && c is not ('.' or '-' or ' '))) return null;
        if (digitos.All(c => c == digitos[0])) return null;   // 000.000.000-00, 111.111.111-11...
        return Verificador(digitos, 9) == digitos[9] - '0' && Verificador(digitos, 10) == digitos[10] - '0' ? digitos : null;
    }

    private static int Verificador(string digitos, int quantos)
    {
        var soma = 0;
        for (var i = 0; i < quantos; i++)
            soma += (digitos[i] - '0') * (quantos + 1 - i);
        var resto = soma * 10 % 11;
        return resto == 10 ? 0 : resto;
    }
}
