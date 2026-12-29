# How Taza Works: Workflow and User Stories

This explains the business in plain language: what happens to an order, who does what, and what each person needs from the system. It describes the system as built (v1.0). Names and amounts in the examples are made up.

## 1. The business in one minute

Taza makes things to order. A client asks for something, such as banners, flyers or T-shirts, and Taza designs it, makes a sample, produces the full quantity, collects the money and hands it over.

- **The 2nd floor prints** and has its own material store (paper, ink, vinyl).
- **The 6th floor makes garments** and has its own store (fabric, thread).
- One order can need both floors. This is called a **mixed order**.

Three things usually go wrong in a business like this, and most of the rules exist to prevent them:

| Problem | Rule that prevents it |
|---|---|
| Producing 1,000 pieces the client doesn't like | The client approves the design, then a sample, before full production |
| Starting work and running out of material | Production can't start until the materials are ready |
| Handing over goods and never being paid | Delivery needs full payment, or credit approved by the Second Manager |

## 2. The life of an order

| # | Step | Who does it | What must be true to move on |
|---|---|---|---|
| 1 | Take the order: client, items, prices, deadline, payment terms | First or Second Manager | At least one print or garment item |
| 2 | Assign a designer | Second Manager | Deposit paid, if the order requires it before design |
| 3 | Make the design and upload it (called a **proof**) | Designer | A file is uploaded |
| 4 | Send the proof to the client | First or Second Manager | Records how it was sent (Telegram, WhatsApp, in person and so on) |
| 5 | **Gate 1: record the client's answer on the design** | First or Second Manager | Approved. If changes are wanted, back to step 3 |
| 6 | Make one sample of each item | The floor that makes it | A photo of the sample |
| 7 | Show the sample to the client | First or Second Manager | |
| 8 | **Gate 2: record the client's answer on the sample** | First or Second Manager | Approved. If not, redo the sample or go back to design |
| 9 | List the materials needed; the system reserves them from stock | Second Manager | Nothing short, and any material the client supplies has arrived. Can be done earlier |
| 10 | **Authorize full production** | Second Manager only | Sample approved, materials ready, deposit paid if required |
| 11 | Produce, and log good and wasted pieces | Floor operators and leads | Target quantity reached |
| 12 | Mark production complete | Floor lead | Every floor on the order has finished |
| 13 | Invoice and collect the rest of the money | Accountant | Fully paid, or credit approved by the Second Manager |
| 14 | Deliver | First or Second Manager | Receiver's name and phone. Closes when everything is delivered |

Step 13 often starts earlier: deposits are paid before production, and some clients pay everything upfront. Once production is done and the money is settled, the order becomes "Ready for delivery" by itself.

### When things don't go to plan

- **The client goes quiet:** the First Manager gets a reminder after 3 days without an answer.
- **The order must wait:** either manager puts it **on hold** with a reason and resumes it later. It continues from where it stopped.
- **The order is cancelled:** the Second Manager cancels it with a reason. Reserved materials are released, and the Accountant records whether money already paid is refunded or kept.
- **The client rejects the design or sample:** the manager puts the order on hold or cancels it.
- **A sample isn't needed:** the Second Manager can skip it with a reason, for example on a repeat order.
- **Fewer pieces were made than ordered:** only the Second Manager can accept that, with a reason.

### Ways a client can pay

| Terms | Meaning |
|---|---|
| Full upfront | Everything before work starts (before design or before production) |
| Deposit | Part first (50% unless changed), the rest before delivery |
| On delivery | No deposit; paid when the goods are ready to hand over |
| Credit | Takes the goods now and pays by an agreed date. The Second Manager must approve it |

A **cheque** counts as money only once the bank clears it. Until then it shows as pending.

## 3. Example: one order from start to finish

*A school wants 100 T-shirts and 2 banners for 50,000 ETB, with a 50% deposit before production.*

1. The **First Manager** takes the call and creates the order with two items: banners (print) and T-shirts by size (garment). The **Second Manager** is notified.
2. The **Second Manager** assigns a designer and lists the materials: vinyl from the 2nd floor store and fabric from the 6th.
3. The system reserves the vinyl but finds the fabric is short. It alerts both managers and the garment lead. Fabric is bought, the **Garment Lead** records it as stock in, and the system reserves it for the order.
4. The **Designer** uploads the first design. The **First Manager** sends it on Telegram. The school wants a bigger logo, so the manager records "changes requested" with that note. The designer uploads version 2, and the school approves it.
5. Two sample tickets open automatically: a banner on the 2nd floor and a T-shirt on the 6th. Each floor makes its sample and uploads a photo.
6. The **First Manager** shows both samples to the school, and they're approved.
7. The school pays 25,000 ETB, and the **Accountant** records it.
8. The **Second Manager** sees that the sample, materials and deposit are all in order and authorizes production. The reserved materials are taken out of stock.
9. The **operators** log what they make each day. The banners finish first; the order stays in production until the T-shirts are done too.
10. The **Accountant** is told production is complete, issues the final invoice and records the last 25,000 ETB.
11. The order becomes "Ready for delivery" and the **First Manager** is notified. They deliver, record who received the goods, attach a photo of the signed note, and the order closes.

## 4. User stories by person

### First Manager: looks after the client

*Talks to clients, takes orders, gets approvals and hands over the goods.*

- As the First Manager, I want to **create an order with items, prices and a deadline**, so that nothing the client asked for is forgotten.
- I want to **give the client a printed quotation**, so that we agree on the price in writing.
- I want to **see when a design is ready and record how I sent it**, so that I know which clients I'm waiting for.
- I want to **record exactly what the client said**, so that there's no argument later about what they approved.
- I want to **be reminded when a client hasn't answered or a deadline is close**, so that orders don't go quiet.
- I want to **see what stage every order is at**, so that I can answer a client on the phone straight away.
- I want to **be told when an order is ready and record who received it**, so that we can prove delivery.

**Can't:** authorize production, approve credit, cancel an order directly, record payments, change stock or manage users.

### Second Manager: runs production and makes the big decisions

*Has every permission. Decides what gets made, when, and on what terms.*

- As the Second Manager, I want to **assign each new order to a designer**, so that work starts with the right person.
- I want to **list the materials an order needs and have them reserved**, so that two orders don't count on the same stock.
- I want to **authorize production only when the sample, materials and deposit are in order**, so that we don't waste money.
- I want to **see why an order is blocked**, so that I know what to fix.
- I want to **approve credit with an amount and due date**, so that trusted clients can pay later without us losing track.
- I want to **approve or reject damage reports with a photo**, so that stock doesn't disappear without explanation.
- I want to **count the stock and correct differences**, so that the system matches the shelves.
- I want to **see reports and a record of who changed what**, so that I can trust the numbers.
- I want to **add staff and switch off accounts**, so that only current employees have access.

### Designer: makes the artwork

*Works from a queue. Sees no prices.*

- As a Designer, I want to **see my jobs sorted by deadline**, so that I know what to do next.
- I want to **take a job nobody is assigned to**, so that I can keep working when my queue is empty.
- I want to **see the order details and the client's files**, so that I design the right thing.
- I want to **upload a new version without losing the old ones**, so that we can always look back.
- I want to **read the client's exact change notes**, so that I fix the right thing the first time.

**Can't:** see prices, upload to another designer's order, or approve a design for the client.

### Accountant: looks after the money

- As the Accountant, I want to **record cash, bank transfers and cheques against an order**, so that we always know what is still owed.
- I want to **follow a cheque from received to deposited to cleared or bounced**, so that we don't deliver against money we don't have.
- I want to **be told when production is complete**, so that I can send the final invoice.
- I want to **correct a mistake by reversing a payment with a reason**, so that the history stays honest. Payments are never edited or deleted.
- I want to **see who owes us and who is late**, so that I can follow up.
- I want to **record whether money is refunded or kept when an order is cancelled**, so that it isn't left open.

**Can't:** create orders, approve credit, or change stock or production.

### Print Lead (2nd floor) and Garment Lead (6th floor): run a floor and its store

*The same job on two floors. Each sees only their own floor's work. They see no prices.*

- As a floor lead, I want to **see every job waiting on my floor**, so that I can plan the day.
- I want to **assign workers to a job**, so that everyone knows what they're doing.
- I want to **see the approved design on the job**, so that we make what the client agreed to.
- I want to **mark a job complete, with extra material used and material returned**, so that the stock stays correct.
- I want to **record material arriving in my store**, so that waiting orders can move.
- I want to **report damaged material with a photo**, so that it's written off properly once approved.
- I want to **send and receive material between the two stores**, so that both stores' numbers stay right.
- I want to **be warned when material is low**, so that we can buy more in time.

**Can't:** start full production without authorization, complete a job below its target, approve their own damage reports, or see the other floor's jobs.

### Print Operator and Garment Operator: do the work

*Use the system on their own phone with a few large buttons. They see no prices.*

- As an operator, I want to **see my floor's jobs on my phone**, so that I don't have to ask what's next.
- I want to **start a job with one tap**, so that the managers can see it's moving.
- I want to **pause a job and say why** (machine breakdown, missing material, power cut), so that the delay is understood.
- I want to **photograph a finished sample**, so that it can be shown to the client.
- I want to **enter how many good and wasted pieces I made**, by size for garments, so that everyone sees the progress.
- I want to **use it in Amharic**, so that it's easy to follow.

**Can't:** see stock, clients or other floors, assign workers, or mark full production complete.

### System Admin: looks after accounts

- As the System Admin, I want to **create accounts with the right role and floor**, so that each person sees only what they need.
- I want to **reset passwords and switch off accounts**, so that people who leave lose access.

**Can't:** see orders, clients, stock or money.

### The client

*Doesn't log in.* Clients deal with the managers by phone, Telegram, WhatsApp or in person, and the managers record their answers.

- As a client, I want to **see the design and a real sample before you make everything**, so that I get what I expected.
- I want to **know the price and payment terms upfront**, so that there are no surprises.
- I want to **get my order on time**.

## 5. Who gets told what

| When this happens | These people are told |
|---|---|
| New order | Second Manager |
| Designer assigned, or changes requested | That designer |
| Design uploaded, or sample ready | Both managers |
| Client answers on a design | Second Manager and that designer |
| Client answers on a sample | Second Manager and the floor lead |
| New job for a floor | That floor's lead |
| Worker assigned to a job | The lead and that worker |
| Production complete | Both managers and the Accountant |
| Ready for delivery | First Manager |
| Payment received or cheque bounced | Accountant and Second Manager |
| Stock low or out, or an order is short of material | Both managers and that store's lead |
| Damage reported | Second Manager |
| Deadline in 2 days, or passed | Both managers and the person assigned |
| Credit overdue | Accountant daily, Second Manager weekly |

Alerts appear in the app, and on Telegram for people who have linked it.

## 6. Questions to ask Taza

The system already does one thing for each of these. Check it matches how they really work.

1. When a client pays the First Manager in cash, who records it? *Now: only the Accountant or Second Manager can.*
2. Can a client with no credit limit get credit? *Now: yes, with no maximum, if the Second Manager approves.*
3. Do repeat orders skip the sample? *Now: only the Second Manager can skip it, with a reason.*
4. What happens when the Second Manager is away? *Now: nobody else can assign designers, authorize production or approve credit.*
5. Is it fine that the Second Manager can approve credit, record payments and reverse them, all alone? *Now: yes; the audit log records it, but only the Second Manager can open the log.*
6. Do they really make a sample for every order, even small or urgent ones? *Now: a sample is expected unless it's switched off on the order.*
7. Who buys material when it runs out? *Now: the system warns people and records what arrives. It doesn't manage purchase orders.*
8. With "on delivery" terms, does the client pay when the goods arrive at their door? *Now: the payment must be recorded first, and only then can the delivery be recorded.*

## 7. Words you'll hear

| Word | Meaning |
|---|---|
| Proof | The design file shown to the client for approval |
| Gate | A point the order can't pass until something is approved |
| Ticket | One job on one floor, for a sample or for full production |
| Mass production | Making the full quantity, after the sample is approved |
| Reserved stock | Material still on the shelf but promised to an order |
| Available stock | What is on the shelf minus what is reserved |
| Receivables | Money clients still owe |
| Reversal | A new entry that cancels out a wrong payment |
