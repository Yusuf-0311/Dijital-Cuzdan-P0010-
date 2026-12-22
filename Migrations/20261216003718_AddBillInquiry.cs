using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SecureWallet.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddBillInquiry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "Billers",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShortName",
                table: "Billers",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "PaidBills",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BillerId = table.Column<int>(type: "integer", nullable: false),
                    SubscriberNo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Period = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TransactionId = table.Column<int>(type: "integer", nullable: false),
                    PaidAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaidBills", x => x.Id);
                    table.CheckConstraint("CK_PaidBills_Amount_Positive", "\"Amount\" > 0");
                    table.CheckConstraint("CK_PaidBills_Period", "\"Period\" BETWEEN 200001 AND 299912");
                    table.ForeignKey(
                        name: "FK_PaidBills_Billers_BillerId",
                        column: x => x.BillerId,
                        principalTable: "Billers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaidBills_Transactions_TransactionId",
                        column: x => x.TransactionId,
                        principalTable: "Transactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "City", "Name", "ShortName" },
                values: new object[] { "Ankara", "Ankara Kent Elektrik Dağıtım", "AKEDAŞ" });

            migrationBuilder.UpdateData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "City", "Name", "ShortName" },
                values: new object[] { "Ankara", "Ankara Kent Su İdaresi", "AKSU" });

            migrationBuilder.UpdateData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "City", "Name", "ShortName" },
                values: new object[] { "Ankara", "Ankara Kent Doğalgaz", "AKGAZ" });

            migrationBuilder.UpdateData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 4,
                columns: new[] { "City", "ShortName" },
                values: new object[] { null, "HIZLINET" });

            migrationBuilder.UpdateData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 5,
                columns: new[] { "City", "ShortName" },
                values: new object[] { null, "MAVİ" });

            migrationBuilder.UpdateData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 6,
                columns: new[] { "City", "Name", "ShortName" },
                values: new object[] { null, "Asi Vadisi Üniversitesi", "AVÜ" });

            migrationBuilder.InsertData(
                table: "Billers",
                columns: new[] { "Id", "Category", "City", "IsActive", "Name", "ShortName", "SubscriberNoLabel" },
                values: new object[,]
                {
                    { 7, "Electricity", "İstanbul", true, "Boğaziçi Kent Elektrik Dağıtım", "BKEDAŞ", "Tesisat No" },
                    { 8, "Electricity", "İzmir", true, "Ege Körfez Elektrik Dağıtım", "EKEDAŞ", "Tesisat No" },
                    { 9, "Electricity", "Hatay", true, "Amanos Elektrik Dağıtım", "AMEDAŞ", "Tesisat No" },
                    { 10, "Water", "İstanbul", true, "Marmara Kent Su İdaresi", "MKSU", "Abone No" },
                    { 11, "Water", "İzmir", true, "Körfez Su ve Kanal İdaresi", "KÖSKİ", "Abone No" },
                    { 12, "Water", "Hatay", true, "Asi Vadisi Su İdaresi", "AVSU", "Abone No" },
                    { 13, "NaturalGas", "İstanbul", true, "Marmara Doğalgaz Dağıtım", "MARGAZ", "Abone No" },
                    { 14, "NaturalGas", "İzmir", true, "Kordon Doğalgaz", "KORGAZ", "Abone No" },
                    { 15, "NaturalGas", "Hatay", true, "Amanos Doğalgaz", "AMGAZ", "Abone No" },
                    { 16, "Internet", null, true, "FiberYol İnternet", "FIBERYOL", "Hizmet No" },
                    { 17, "Internet", null, true, "Anadolu Net", "ANADOLUNET", "Hizmet No" },
                    { 18, "Internet", null, true, "Kuzey Telekom İnternet", "KUZEYTEL", "Hizmet No" },
                    { 19, "MobilePhone", null, true, "Yıldız GSM", "YILDIZ", "Telefon No" },
                    { 20, "MobilePhone", null, true, "Turuncu Telekom", "TURUNCU", "Telefon No" },
                    { 21, "Education", null, true, "Kızılırmak Teknik Üniversitesi", "KIZTÜ", "Öğrenci No" },
                    { 22, "Education", null, true, "Ege Kıyı Üniversitesi", "EKÜ", "Öğrenci No" },
                    { 23, "Education", null, true, "Marmara Bilim Üniversitesi", "MBÜ", "Öğrenci No" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Billers_Category_City",
                table: "Billers",
                columns: new[] { "Category", "City" });

            migrationBuilder.CreateIndex(
                name: "IX_PaidBills_BillerId_SubscriberNo_Period",
                table: "PaidBills",
                columns: new[] { "BillerId", "SubscriberNo", "Period" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaidBills_TransactionId",
                table: "PaidBills",
                column: "TransactionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PaidBills");

            migrationBuilder.DropIndex(
                name: "IX_Billers_Category_City",
                table: "Billers");

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 7);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 8);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 9);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 10);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 11);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 12);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 13);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 14);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 15);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 16);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 17);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 18);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 19);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 20);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 21);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 22);

            migrationBuilder.DeleteData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 23);

            migrationBuilder.DropColumn(
                name: "City",
                table: "Billers");

            migrationBuilder.DropColumn(
                name: "ShortName",
                table: "Billers");

            migrationBuilder.UpdateData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 1,
                column: "Name",
                value: "Kent Elektrik Dağıtım");

            migrationBuilder.UpdateData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 2,
                column: "Name",
                value: "Şehir Su İdaresi");

            migrationBuilder.UpdateData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 3,
                column: "Name",
                value: "Anadolu Doğalgaz");

            migrationBuilder.UpdateData(
                table: "Billers",
                keyColumn: "Id",
                keyValue: 6,
                column: "Name",
                value: "Üniversite Harç Ödemeleri");
        }
    }
}
