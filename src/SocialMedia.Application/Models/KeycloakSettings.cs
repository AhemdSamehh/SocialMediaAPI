using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SocialMedia.Application.Models
{
    public class KeycloakSettings
    {
        public string? Realm { get; set; }
        public string? BaseUrl { get; set; }
        public string? ClientId { get; set; }
        public string? ClientSecret { get; set; }
        public string? AdminClientSecret { get; set; }
        public string? AdminClientId { get; set; }


    }
}
