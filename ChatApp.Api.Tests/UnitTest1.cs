// ﻿using Xunit;

// namespace ChatApp.Api.Tests;

// public class UnitTest1
// {
//     [Fact]
//     public void ValidMessageRequest_ContainsUserAndText()
//     {
//         // Arrange
//         var user = "Mayank";
//         var text = "Hello ChatApp";

//         // Act
//         var request = new TestMessageRequest(user, text);

//         // Assert
//         Assert.Equal("Mayank", request.User);
//         Assert.Equal("Hello ChatApp", request.Text);
//     }

//     private record TestMessageRequest(string User, string Text);
// }


using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace ChatApp.Api.Tests;

public class UnitTest1 : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public UnitTest1(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task UnknownEndpoint_ReturnsNotFound()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/coverage-test-endpoint");

        Assert.Equal(
            System.Net.HttpStatusCode.NotFound,
            response.StatusCode);
    }
}
