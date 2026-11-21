-- Données de démonstration FICTIVES (aucune donnée personnelle réelle).
-- Les identifiants gardent la même numérotation que ton jeu d'origine.
-- Mot de passe de démo de tous les comptes : "demo-password" (stocké haché bcrypt).

INSERT INTO utilisateurs (id_utilisateur, mot_de_passe, nom, prenom, adresse, telephone, email, situation)
SELECT v.id, crypt('demo-password', gen_salt('bf')), v.nom, v.prenom, v.adresse, v.tel, v.email, v.sit
FROM (VALUES
 (1,'Client',  'Alice','14 Rue Exemple, 75014 Paris','0600000001','client1@example.com','actif'),
 (2,'Client',  'Bruno','22 Rue Exemple, 75018 Paris','0600000002','client2@example.com','actif'),
 (3,'Cuisinier','Chloe','31 Rue Exemple, 75011 Paris','0600000003','cuisinier1@example.com','actif'),
 (4,'Cuisinier','David','7 Rue Exemple, 75012 Paris', '0600000004','cuisinier2@example.com','actif'),
 (5,'Cuisinier','Emma', '5 Rue Exemple, 75017 Paris', '0600000005','cuisinier3@example.com','actif'),
 (6,'Cuisinier','Farid','22 Rue Exemple, 75008 Paris','0600000006','cuisinier4@example.com','actif'),
 (7,'Cuisinier','Gaia', '45 Rue Exemple, 75010 Paris','0600000007','cuisinier5@example.com','actif'),
 (8,'Entreprise A',NULL,'1 Avenue Exemple, 75008 Paris','0100000008','contact-a@example.com','Inactif'),
 (9,'Entreprise B',NULL,'2 Avenue Exemple, 75017 Paris','0100000009','contact-b@example.com','actif'),
 (10,'Entreprise C',NULL,'3 Avenue Exemple, 92400 Courbevoie','0100000010','contact-c@example.com','actif'),
 (11,'Entreprise D',NULL,'4 Avenue Exemple, 94200 Ivry','0100000011','contact-d@example.com','actif'),
 (12,'Entreprise E',NULL,'5 Avenue Exemple, 75017 Paris','0100000012','contact-e@example.com','actif'),
 (13,'Client',  'Hugo', '9 Rue Exemple, 75015 Paris','0600000013','client3@example.com','actif')
) AS v(id, nom, prenom, adresse, tel, email, sit);

INSERT INTO clients VALUES (1,'particulier'),(2,'particulier'),(8,'entreprise'),(9,'entreprise'),
  (10,'entreprise'),(11,'entreprise'),(12,'entreprise'),(13,'particulier');
INSERT INTO cuisiniers VALUES (3),(4),(5),(6),(7);

INSERT INTO plats (id_plat, nom, prix, nb_plats_dispo, id_utilisateur, nationalite, situation) VALUES
 (1,'Tartare de Thon au Sesame Noir',22.50,15,3,'japon','actif'),
 (2,'Pave de Veau au Miel et Romarin',25.00,10,3,'france','actif'),
 (3,'Risotto a la Truffe Blanche',18.00,20,3,'italie','actif'),
 (4,'Sole Meuniere au Beurre Clarifie',30.00,8,4,'france','actif'),
 (5,'Gnocchis de Patate Douce au Beurre de Sauge',16.00,25,4,'italie','actif'),
 (6,'Curry Rouge de Canard aux Mangues',21.00,12,5,'thaïlande','actif'),
 (7,'Tacos au Canard Confit et Sauce Tamarind',14.50,30,5,'mexique','actif'),
 (8,'Salade de Chevre Chaud au Miel et Noix',12.00,18,6,'france','actif'),
 (9,'Pate en Croute de Canard et Foie Gras',28.00,6,7,'france','actif'),
 (10,'Ravioles de Homard au Bouillon d’Herbes',27.50,5,7,'vietnam','actif'),
 (11,'Poulet',14.00,4,3,'france','actif');

INSERT INTO ingredients VALUES
 (1,'Oignon','2027-03-30',10),(2,'Poisson','2027-03-25',6),(3,'Carotte','2027-04-05',15),
 (4,'Tomate','2027-02-20',8),(5,'Pommes de terre','2027-06-01',25),(6,'Poivron','2027-03-10',6),
 (7,'Poulet','2027-02-28',5),(8,'Boeuf haché','2027-04-01',8),(9,'Riz','2027-12-31',50),(10,'Pâtes','2027-06-30',40);

INSERT INTO composer VALUES
 (1,1,0.05),(1,2,0.15),(2,1,0.03),(2,3,0.05),(2,8,0.2),(3,1,0.04),(3,9,0.12),(4,1,0.02),(4,2,0.18),
 (5,1,0.03),(5,5,0.25),(6,1,0.03),(6,6,0.06),(6,7,0.2),(7,4,0.03),(7,6,0.05),(7,7,0.12),(8,1,0.02),
 (8,3,0.05),(9,1,0.02),(9,7,0.15),(10,1,0.02),(10,10,0.1);

INSERT INTO livraisons (id_livraison, date_heure_livraison, prix_livraison, temps_livraison) VALUES
 (1,'2025-01-05 14:30',5,25),(2,'2025-01-08 10:15',7,20),(3,'2025-01-12 18:45',5,28),
 (4,'2025-01-15 12:00',4,22),(5,'2025-01-18 16:20',8,27),(6,'2025-01-20 09:10',4,19),
 (7,'2025-01-22 20:50',6,26),(8,'2025-01-25 13:25',7,24),(9,'2025-01-27 15:10',5,23),
 (10,'2025-01-30 22:00',8,29),(11,'2025-05-03 11:38',5,15),(12,'2025-05-03 11:41',5,15),
 (13,'2025-05-03 13:05',5,15);

INSERT INTO commandes (id_commande, date_heure_commande, moyen_paiement, etat, id_livraison, id_utilisateur) VALUES
 (1,'2025-01-05 13:00','CB','Valide',1,1),(2,'2025-01-06 16:30','PayPal','Valide',2,2),
 (5,'2025-01-12 12:15','CB','Valide',5,1),(6,'2025-01-15 20:30','PayPal','Valide',6,2),
 (8,'2025-01-20 09:45','CB','Valide',8,11),(9,'2025-01-22 17:30','PayPal','Valide',9,8),
 (10,'2025-01-25 13:15','CB','Valide',10,9),(11,'2025-05-03 11:38','CB','Valide',11,1),
 (12,'2025-05-03 11:41','CB','Valide',12,1),(13,'2025-05-03 13:05','CB','Valide',13,1);

INSERT INTO lignes_de_commande (numero_de_ligne, id_commande, quantite, id_plat) VALUES
 (1,1,2,1),(1,2,2,1),(1,5,3,8),(1,6,3,2),(1,8,2,5),(1,9,4,6),(1,10,5,1),(1,11,2,1),(1,12,2,1),
 (1,13,2,1),(2,1,1,2),(2,2,2,4),(2,5,2,9),(2,11,1,2),(2,12,1,2),(2,13,3,7),(3,2,1,5);

INSERT INTO livrer VALUES (3,1),(4,2),(5,3),(6,4),(7,5),(3,6),(3,7),(4,8),(5,9),(6,10),(3,11),(3,12),(3,13);

INSERT INTO evaluer (id_plat, id_utilisateur, note, commentaire) VALUES
 (1,1,4.5,'Excellent, très frais.'),(1,2,4.7,'Très bon tartare.'),(2,1,4.0,'Bon, un peu sucré.'),
 (2,2,4.5,'Viande tendre.'),(2,11,4.8,'Parfaitement cuit.'),(4,2,4.2,'Bien cuite.'),
 (5,2,3.8,'Un peu gras.'),(6,1,4.6,'Très savoureux.'),(7,1,4.0,'Super.'),(7,11,4.3,'Un peu petit.'),
 (8,1,4.3,'Bonne salade.'),(9,1,4.0,'Bon, pâte à améliorer.');

INSERT INTO evaluation (id_utilisateur_cuisinier, id_utilisateur_client, note, commentaire) VALUES
 (3,1,4.5,'Commande respectée.'),(3,2,4.2,'Réactif.'),(4,1,4.0,'Sérieux.'),(4,2,3.7,'Léger retard.'),
 (5,1,3.8,'Quelques minutes de retard.'),(5,11,4.6,'Parfait.'),(6,1,4.3,'Rapide.');

-- Les identifiants ont été insérés explicitement : on recale les séquences IDENTITY.
SELECT setval(pg_get_serial_sequence('utilisateurs','id_utilisateur'), (SELECT max(id_utilisateur) FROM utilisateurs));
SELECT setval(pg_get_serial_sequence('plats','id_plat'),               (SELECT max(id_plat) FROM plats));
SELECT setval(pg_get_serial_sequence('livraisons','id_livraison'),     (SELECT max(id_livraison) FROM livraisons));
SELECT setval(pg_get_serial_sequence('commandes','id_commande'),       (SELECT max(id_commande) FROM commandes));
