# ScanSpend-Backend

ScanSpend-Backend is a secure, high-performance REST API designed to power the **ScanSpend** mobile app. It provides robust expense tracking, receipt itemization, and secure JWT/Google authentication. Built using **ASP.NET Core (.NET 10)** and **MySQL**.

---

## 🚀 Tech Stack & Libraries

* **Framework**: ASP.NET Core (.NET 10.0)
* **Database**: MySQL (via Pomelo Entity Framework Core MySql)
* **Authentication**: JWT Bearer Tokens & Google Sign-In API (`Google.Apis.Auth`)
* **ORM**: Entity Framework Core (Code-First Migrations)
* **Documentation**: Swagger/OpenAPI with preconfigured global JWT authorization
* **Security**: BCrypt.Net-Next (for secure password hashing)

---

## ✨ Features

- **Receipt Processing Support**: Tailored models & endpoints to parse and store receipt scanning payloads (receipt image fields, merchant info, date, line items, and totals).
- **JWT & Google Authentication**: Seamless user registration/login flow alongside secure third-party Google token validation.
- **Global Error Handling**: Custom middleware ensuring standard JSON error formats for all API exceptions.
- **Swagger Documentation**: Complete swagger testing UI with a preconfigured global authorization header.

---

## 🛠️ Getting Started

### 1. Prerequisites
Ensure you have the following installed on your machine:
- [.NET 10.0 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)
- [MySQL Server](https://dev.mysql.com/downloads/installer/)

### 2. Database & Environment Configuration
1. Duplicate `appsettings.Example.json` and rename it to `appsettings.json` (which is ignored by Git).
2. Configure your MySQL Connection String and JWT token secrets under the corresponding fields:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=scanspend_db;User=your_user;Password=your_password;"
  },
  "Jwt": {
    "Key": "your_very_secure_long_jwt_secret_key_here",
    "Issuer": "ScanSpendAPI",
    "Audience": "ScanSpendUsers"
  }
}
```

### 3. Run Database Migrations
Use the .NET Entity Framework tools to apply migrations and build the schema in your MySQL server:
```bash
dotnet ef database update
```

### 4. Running the Application
To run the server in development mode:
```bash
dotnet run
# or to auto-reload on code changes
dotnet watch
```
Once started, you can access the Swagger UI to test the endpoints at:
`https://localhost:<port>/swagger` or `http://localhost:<port>/swagger`

---

## 📁 Project Structure

```text
├── Controllers/            # API Endpoints (Auth, Expenses)
├── Data/                   # DbContext & Database Configurations
├── DTOs/                   # Data Transfer Objects (Payload models)
├── Middleware/             # Global exception interceptor
├── Migrations/             # Entity Framework Core database migrations
├── Models/                 # Database Entity Models (User, Expense, ExpenseItem)
├── Properties/             # launchSettings.json configurations
├── Program.cs              # Application bootstrapping & DI registrations
└── appsettings.Example.json# Configuration template
```
