using System.ComponentModel.DataAnnotations;

namespace ConexaoSolidaria.UsersAPI.DTOs;

public record RegisterDonorRequest(
    [Required(ErrorMessage = "O nome completo é obrigatório.")]
    [MinLength(3, ErrorMessage = "O nome completo deve ter pelo menos 3 caracteres.")]
    string NomeCompleto,

    [Required(ErrorMessage = "O e-mail é obrigatório.")]
    [EmailAddress(ErrorMessage = "Formato de e-mail inválido.")]
    string Email,

    [Required(ErrorMessage = "O CPF é obrigatório.")]
    string Cpf,

    [Required(ErrorMessage = "A senha é obrigatória.")]
    [MinLength(6, ErrorMessage = "A senha deve ter no mínimo 6 caracteres.")]
    string Senha
);

public record LoginRequest(
    [Required(ErrorMessage = "O e-mail é obrigatório.")]
    [EmailAddress(ErrorMessage = "Formato de e-mail inválido.")]
    string Email,

    [Required(ErrorMessage = "A senha é obrigatória.")]
    string Senha
);

public record AuthResponse(
    string Token,
    DateTime ExpiraEmUtc,
    UserResponse Usuario
);

public record UserResponse(
    Guid Id,
    string NomeCompleto,
    string Email,
    string Cpf,
    string Role,
    DateTime CriadoEmUtc
);
