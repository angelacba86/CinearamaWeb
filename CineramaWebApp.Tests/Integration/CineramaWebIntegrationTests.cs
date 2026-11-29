using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CineramaWebApp.Models.DTOs;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace CineramaWebApp.Tests.Integration
{
    public class CineramaWebIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> _factory;

        public CineramaWebIntegrationTests(WebApplicationFactory<Program> factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task Get_AccountLogin_DebeRedirigirAIdentificacion()
        {
            var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false
            });

            var response = await client.GetAsync("/Account/Login");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/Venta/Identificacion", response.Headers.Location?.OriginalString);
        }

        [Fact]
        public async Task Get_VentaIdentificacion_DebeRetornarOkConOpcionesDeAcceso()
        {
            var client = _factory.CreateClient();

            var response = await client.GetAsync("/Venta/Identificacion");
            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("IDENTIFÍCATE", html);
            Assert.Contains("Iniciar Sesión", html);
            Assert.Contains("Regístrate", html);
            Assert.Contains("Invitado", html);
        }

        [Fact]
        public async Task Get_VentaPago_DebeRetornarOkConSeccionFidelizacionYPago()
        {
            var client = _factory.CreateClient();

            var response = await client.GetAsync("/Venta/Pago");
            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Programa de Fidelización Cinerama", html);
            Assert.Contains("Yape / Plin", html);
            Assert.Contains("CONFIRMAR Y PAGAR", html);
        }

        [Fact]
        public async Task Get_CuentaMiCuenta_SinAutenticar_DebeRedirigirALogin()
        {
            var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false
            });

            var response = await client.GetAsync("/Cuenta/MiCuenta");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/Account/Login", response.Headers.Location?.OriginalString ?? "");
        }

        [Fact]
        public async Task Post_ProcesarCompra_SinAsientos_DebeRetornarErrorAmigableJson()
        {
            var client = _factory.CreateClient();

            var payload = new VentaRequestDTO
            {
                IdFuncion = 1,
                IdUsuario = 1,
                ListaAsientos = new List<int>()
            };

            var response = await client.PostAsJsonAsync("/Venta/ProcesarCompra", payload);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.False(json.GetProperty("exito").GetBoolean());
            Assert.Contains("butaca", json.GetProperty("mensaje").GetString(), StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Post_WatsonWebhook_SinHeaderSecreto_DebeRetornar401Unauthorized()
        {
            var client = _factory.CreateClient();

            var response = await client.PostAsJsonAsync("/api/watson/webhook", new WatsonWebhookRequestDTO
            {
                Intent = "soporte_compra"
            });

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Post_WatsonWebhook_ConHeaderSecretoValido_DebeResponder200Ok()
        {
            var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Watson-Secret", "cinerama-watson-secret-2026");

            var response = await client.PostAsJsonAsync("/api/watson/webhook", new WatsonWebhookRequestDTO
            {
                Intent = "soporte_compra"
            });
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(json.GetProperty("exito").GetBoolean());
            Assert.Contains("Yape/Plin", json.GetProperty("respuestaTexto").GetString());
        }
    }
}
