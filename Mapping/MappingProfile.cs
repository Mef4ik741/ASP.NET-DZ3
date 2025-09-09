using System.Text.RegularExpressions;
using Auth.API.DTOs;
using Auth.Data.Data.Models;
using AutoMapper;

namespace Auth.API.Mapping;

public class MappingProfile : Profile
{
    public MappingProfile()
    {
            CreateMap<RegisterRequestDTO, User>()
            .ForMember(dest => dest.Email, opt => opt.MapFrom(src => src.Email))
            .ForMember(dest => dest.Password, opt => opt.MapFrom(src => src.Password))
            .ForMember(dest => dest.Id, opt => opt.Ignore()) 
            .ForMember(dest => dest.UserRoles, opt => opt.Ignore()); 
    }

    private static string ValidateEmail(string email)
    {
        var emailPattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";
        if (!Regex.IsMatch(email, emailPattern))
            throw new ArgumentException("Invalid email format");
        return email;
    }
}