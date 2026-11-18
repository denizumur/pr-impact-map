CREATE
  (f:File {path: 'src/Payments/PaymentClient.cs'}),
  (pay:Service {name: 'Payments'}),
  (ord:Service {name: 'Orders'}),
  (gw:Service {name: 'Gateway'}),
  (f)-[:BELONGS_TO]->(pay),
  (ord)-[:DEPENDS_ON]->(pay),
  (gw)-[:DEPENDS_ON]->(ord),
  (pay)-[:TESTED_BY]->(:Test {name: 'PaymentClientTests'}),
  (ord)-[:TESTED_BY]->(:Test {name: 'OrderServiceTests'}),
  (gw)-[:TESTED_BY]->(:Test {name: 'GatewayRoutesTests'});
