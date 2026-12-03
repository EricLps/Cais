using System.Runtime.InteropServices;
using Cais.Native;

namespace Cais.Services;

/// <summary>Converte um texto como "Ctrl+Alt+E" em teclas e as envia com SendInput.</summary>
internal static class AtalhoTeclado
{
    private const ushort VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_LWIN = 0x5B;

    /// <summary>Tenta interpretar o atalho. Devolve falso se o texto for inválido.</summary>
    public static bool TentarAnalisar(string texto, out List<ushort> modificadores, out ushort tecla)
    {
        modificadores = new List<ushort>();
        tecla = 0;
        if (string.IsNullOrWhiteSpace(texto)) return false;

        foreach (var parte in texto.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (parte.ToLowerInvariant())
            {
                case "ctrl" or "control": modificadores.Add(VK_CONTROL); continue;
                case "alt": modificadores.Add(VK_MENU); continue;
                case "shift": modificadores.Add(VK_SHIFT); continue;
                case "win" or "windows": modificadores.Add(VK_LWIN); continue;
            }

            if (tecla != 0) return false; // só uma tecla "normal"
            tecla = CodigoDaTecla(parte);
            if (tecla == 0) return false;
        }

        return tecla != 0;
    }

    private static ushort CodigoDaTecla(string nome)
    {
        var n = nome.ToUpperInvariant();
        if (n.Length == 1 && (char.IsAsciiLetterUpper(n[0]) || char.IsAsciiDigit(n[0])))
            return n[0]; // VK de A-Z e 0-9 é o próprio código ASCII

        if (n.Length is 2 or 3 && n[0] == 'F' && int.TryParse(n.AsSpan(1), out int f) && f is >= 1 and <= 24)
            return (ushort)(0x70 + f - 1);

        return n switch
        {
            "SPACE" or "ESPACO" => 0x20,
            "ENTER" => 0x0D,
            "TAB" => 0x09,
            "ESC" or "ESCAPE" => 0x1B,
            "HOME" => 0x24,
            "END" => 0x23,
            "INSERT" => 0x2D,
            "DELETE" => 0x2E,
            "PAGEUP" => 0x21,
            "PAGEDOWN" => 0x22,
            "UP" => 0x26,
            "DOWN" => 0x28,
            "LEFT" => 0x25,
            "RIGHT" => 0x27,
            _ => (ushort)0
        };
    }

    /// <summary>Envia o atalho (pressiona modificadores, a tecla, e solta tudo).</summary>
    public static bool Enviar(string texto)
    {
        if (!TentarAnalisar(texto, out var modificadores, out var tecla))
            return false;

        var entradas = new List<INPUT>();
        foreach (var m in modificadores) entradas.Add(Teclado(m, soltar: false));
        entradas.Add(Teclado(tecla, soltar: false));
        entradas.Add(Teclado(tecla, soltar: true));
        for (int i = modificadores.Count - 1; i >= 0; i--) entradas.Add(Teclado(modificadores[i], soltar: true));

        uint enviados = NativeMethods.SendInput((uint)entradas.Count, entradas.ToArray(), Marshal.SizeOf<INPUT>());
        return enviados == entradas.Count;
    }

    private static INPUT Teclado(ushort vk, bool soltar) => new()
    {
        type = NativeMethods.INPUT_KEYBOARD,
        u = new INPUTUNION
        {
            ki = new KEYBDINPUT { wVk = vk, dwFlags = soltar ? NativeMethods.KEYEVENTF_KEYUP : 0 }
        }
    };
}
